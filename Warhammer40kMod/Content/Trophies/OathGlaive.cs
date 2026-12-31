using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Buffs;

using Warhammer40kMod.Common.Ascension;

namespace Warhammer40kMod.Content.Trophies;

/// <summary>
/// Chapter B (Emperor's Wrath) signature melee war-glaive.
/// Left-click performs a twin-tempo close-quarters combo (Crescent Cleave -> Impale Thrust),
/// upgrading into an Oath Sever crescent wave after catching a returning glaive.
/// Right-click hurls the spinning Oath Glaive on a returning boomerang arc; right-clicking again
/// mid-flight triggers a high-speed Snap Recall straight back to the hand.
/// </summary>
public sealed class OathGlaive : ModItem
{
    private const int BaseUseTime = 20;

    public override string Texture => ArmorySprites.WeaponPath(107);

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
    }

    public override void SetDefaults()
    {
        Item.damage = 126;
        Item.DamageType = DamageClass.Melee;
        Item.width = 68;
        Item.height = 68;
        Item.useTime = BaseUseTime;
        Item.useAnimation = BaseUseTime;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.knockBack = 7.5f;
        Item.ArmorPenetration = 16;
        Item.value = Item.sellPrice(gold: 8, silver: 50);
        Item.rare = ItemRarityID.Yellow;
        Item.UseSound = null;
        Item.autoReuse = true;
        Item.shoot = ModContent.ProjectileType<OathGlaiveSwingProj>();
        Item.shootSpeed = 1f;
    }

    public override bool MeleePrefix() => true;

    public override bool AltFunctionUse(Player player) => true;

    public override float UseTimeMultiplier(Player player) =>
        player.altFunctionUse == 2 ? 0.35f : 1f;

    public override float UseAnimationMultiplier(Player player) =>
        player.altFunctionUse == 2 ? 0.35f : 1f;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<OathGlaiveSwingProj>()] > 0)
            return false;

        Projectile thrown = FindOwnedThrow(player);
        if (thrown != null)
        {
            // Cannot melee swing while the glaive is out in flight
            if (player.altFunctionUse != 2)
                return false;

            // Right-click while in flight triggers Snap Recall once (after brief launch clearance)
            return thrown.ai[0] < 3f && thrown.localAI[0] >= 7f;
        }

        return base.CanUseItem(player);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);

        if (player.altFunctionUse == 2)
        {
            Projectile activeThrow = FindOwnedThrow(player);
            if (activeThrow != null)
            {
                // Snap Recall!
                if (activeThrow.ai[0] < 3f)
                {
                    activeThrow.ai[0] = 3f;
                    activeThrow.ai[1] = 0f;
                    activeThrow.tileCollide = false;
                    activeThrow.netUpdate = true;

                    BattleEffects.Play("Honours", player.Center, 0.44f, 0.24f, 2);
                    BattleEffects.Play("Rush", activeThrow.Center, 0.56f, 0.14f, 2);
                    BattleEffects.Kick(activeThrow.Center, 2.2f);
                    ArsenalFx.DirectionalSparks(activeThrow.Center, player.MountedCenter - activeThrow.Center, DustID.GoldFlame, 8, 5.2f, 0.5f, 1.15f);
                }
                return false;
            }

            // Launch returning Oath Glaive throw (avoid spawning inside adjacent solid tiles)
            Vector2 spawnPos = player.MountedCenter + dir * 16f;
            if (!Collision.CanHitLine(player.MountedCenter, 2, 2, spawnPos, 2, 2))
                spawnPos = player.MountedCenter;

            Projectile.NewProjectile(
                source,
                spawnPos,
                dir * 21f,
                ModContent.ProjectileType<OathGlaiveThrowProj>(),
                damage,
                knockback * 0.9f,
                player.whoAmI,
                0f,
                0f,
                450f
            );

            BattleEffects.Play("Rush", player.MountedCenter, 0.58f, -0.04f, 3);
            BattleEffects.Play("Cleave", player.MountedCenter, 0.42f, 0.16f, 2);
            return false;
        }

        // Left-click melee combo (0: Crescent Cleave, 1: Impale Thrust, 2: Catch-Empowered Oath Sever)
        var state = player.GetModPlayer<TrophyPlayer>();
        int step = state.ConsumeOathSwing(out bool empowered);

        float baseDur = step switch
        {
            1 => 16f,
            2 => 22f,
            _ => 18f
        };
        float prefixScale = Math.Clamp(Item.useAnimation / (float)BaseUseTime, 0.55f, 1.5f);
        float speedScale = Math.Max(0.55f, player.GetTotalAttackSpeed(DamageClass.Melee));
        int duration = Math.Clamp((int)MathF.Round(baseDur * prefixScale / speedScale), 10, 28);

        float dmgMult = step switch
        {
            1 => 1.18f,
            2 => 1.55f,
            _ => 1.00f
        };
        float kbMult = step == 2 ? 1.35f : step == 1 ? 1.12f : 1.0f;

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            dir,
            ModContent.ProjectileType<OathGlaiveSwingProj>(),
            Math.Max(1, (int)(damage * dmgMult)),
            knockback * kbMult,
            player.whoAmI,
            step,
            duration
        );
        return false;
    }

    internal static Projectile FindOwnedThrow(Player player)
    {
        int type = ModContent.ProjectileType<OathGlaiveThrowProj>();
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner == player.whoAmI && p.type == type)
                return p;
        }
        return null;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.gameMenu || Main.dedServ || !Main.LocalPlayer.active) return;
        bool surge = Main.LocalPlayer.GetModPlayer<TrophyPlayer>().HasOathSurge;
        tooltips.Add(new TooltipLine(Mod, "OathSurgeStatus", Words.Text(surge ? "Trophies.OathReady" : "Trophies.OathIdle"))
        {
            OverrideColor = surge ? TrophyArt.OathGoldBright : TrophyArt.OathSteel
        });
    }

    public override bool PreDrawInInventory(
        SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor,
        Vector2 origin, float scale)
    {
        Vector2 center = TrophyArt.InventoryCenter(position, frame, origin, scale);
        TrophyArt.DrawOathGlaiveIcon(spriteBatch, center, drawColor, 0f, scale);
        return false;
    }

    public override bool PreDrawInWorld(
        SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        TrophyArt.DrawOathGlaiveIcon(spriteBatch, Item.Center - Main.screenPosition, lightColor, rotation, scale);
        return false;
    }
}

/// <summary>
/// Close-quarters melee actions for OathGlaive:
/// ai[0] = 0: Sweeping Crescent Cleave
/// ai[0] = 1: Forward Impale Thrust
/// ai[0] = 2: Catch-Empowered Oath Sever (wide cleave + golden OathWaveProj release)
/// ai[1] = duration in ticks
/// </summary>
public sealed class OathGlaiveSwingProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/StormLance";

    private int Step => (int)Projectile.ai[0];
    private float Duration => Math.Max(10f, Projectile.ai[1]);
    private bool IsThrust => Step == 1;
    private bool IsOathSever => Step == 2;

    private Player Pilot => Main.player[Projectile.owner];
    private Vector2 Arm => Pilot.RotatedRelativePoint(Pilot.MountedCenter);
    private int Facing => Projectile.velocity.X < 0f ? -1 : 1;
    private float Progress => Math.Clamp(Projectile.localAI[0] / Duration, 0f, 1f);
    private float Reach => IsOathSever ? 122f : IsThrust ? 118f : 104f;

    private bool _waveReleased;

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

    private float SweepEase(float t)
    {
        float windup = IsOathSever ? 0.20f : 0.14f;
        float strike = 0.78f;
        if (t < windup)
            return -0.08f * MathF.Sin(t / windup * MathHelper.PiOver2);
        if (t < strike)
        {
            float s = (t - windup) / (strike - windup);
            return MathHelper.Lerp(-0.08f, 1f, 1f - MathF.Pow(1f - s, 2.5f));
        }
        return 1f + 0.05f * MathF.Sin((t - strike) / (1f - strike) * MathHelper.PiOver2);
    }

    private float SwingAngleAt(float p)
    {
        float aim = Projectile.velocity.ToRotation();
        if (IsThrust)
            return aim;
        float dirSign = Facing * Pilot.gravDir;
        float startOff = IsOathSever ? -2.35f : -1.92f;
        float endOff = IsOathSever ? 1.56f : 1.32f;
        return aim + dirSign * MathHelper.Lerp(startOff, endOff, SweepEase(Math.Clamp(p, 0f, 1f)));
    }

    private float ThrustExtendAt(float p)
    {
        // Snappy pullback -> explosive forward impale -> clean recovery
        if (p < 0.16f) return MathHelper.Lerp(0f, -14f, p / 0.16f);
        if (p < 0.54f)
        {
            float s = (p - 0.16f) / 0.38f;
            return MathHelper.Lerp(-14f, 44f, 1f - MathF.Pow(1f - s, 2.6f));
        }
        float r = (p - 0.54f) / 0.46f;
        return MathHelper.Lerp(44f, 0f, r * r);
    }

    public override bool? CanDamage()
    {
        float p = Progress;
        return IsThrust
            ? (p is >= 0.18f and <= 0.72f ? null : false)
            : (p is >= 0.14f and <= 0.80f ? null : false);
    }

    public override void AI()
    {
        Player p = Pilot;
        if (!p.active || p.dead || p.noItems || p.CCed || p.HeldItem?.ModItem is not OathGlaive)
        {
            Projectile.Kill();
            return;
        }

        Projectile.localAI[0]++;
        float prog = Progress;

        if (Projectile.localAI[1] == 0f && prog >= 0.14f)
        {
            Projectile.localAI[1] = 1f;
            if (IsOathSever)
            {
                BattleEffects.Play("Cleave", Arm, 0.70f, -0.06f, 3);
                BattleEffects.Play("Honours", Arm, 0.42f, 0.18f, 2);
                BattleEffects.Kick(Arm, 3.0f);
            }
            else if (IsThrust)
            {
                BattleEffects.Play("Rush", Arm, 0.62f, 0.18f, 3);
            }
            else
            {
                BattleEffects.Play("Cleave", Arm, 0.56f, 0.06f, 3);
            }
        }

        // Catch-empowered Oath Sever launches a golden crescent wave at swing midpoint
        if (IsOathSever && !_waveReleased && prog >= 0.40f)
        {
            _waveReleased = true;
            if (Projectile.owner == Main.myPlayer)
            {
                Vector2 waveDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing);
                int waveDmg = Math.Max(1, (int)(Projectile.damage * 0.52f));
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    Arm + waveDir * 44f,
                    waveDir * 14.5f,
                    ModContent.ProjectileType<OathWaveProj>(),
                    waveDmg,
                    Projectile.knockBack * 0.65f,
                    Projectile.owner
                );
            }
        }

        if (Projectile.localAI[0] > Duration)
        {
            Projectile.Kill();
            return;
        }

        float angle = SwingAngleAt(prog);
        Vector2 dir = angle.ToRotationVector2();
        float ext = IsThrust ? ThrustExtendAt(prog) : 0f;

        p.ChangeDir(Facing);
        p.heldProj = Projectile.whoAmI;
        p.SetDummyItemTime(2);
        p.itemRotation = MathHelper.WrapAngle(angle + (Facing < 0 ? MathHelper.Pi : 0f));
        p.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, angle - MathHelper.PiOver2);

        Projectile.Center = Arm + dir * (Reach * 0.52f + ext * 0.5f);
        Projectile.rotation = angle;
        Projectile.spriteDirection = Facing;
        Projectile.timeLeft = 2;

        if (!Main.dedServ && prog is >= 0.16f and <= 0.78f)
        {
            Vector2 tip = Arm + dir * (IsThrust ? (Reach - 28f + ext) : Reach);
            float flash = BattleEffects.Flash;
            Lighting.AddLight(tip, 0.85f * flash, 0.68f * flash, 0.24f * flash);
            if (Main.rand.NextBool(BattleEffects.Reduced ? 4 : 2))
            {
                int dust = IsOathSever ? DustID.GoldFlame : DustID.Enchanted_Gold;
                ArsenalFx.DirectionalSparks(tip, dir, dust, 1, 3.6f, 0.6f, IsOathSever ? 1.1f : 0.9f);
            }
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float prog = Progress;
        if (IsThrust)
        {
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX * Facing);
            float ext = ThrustExtendAt(prog);
            return Targeting.Hits(targetHitbox, Arm + dir * 16f, Arm + dir * (Reach - 24f + ext), 26f);
        }

        float aNow = SwingAngleAt(prog);
        Vector2 dNow = aNow.ToRotationVector2();
        float width = IsOathSever ? 28f : 22f;
        if (Targeting.Hits(targetHitbox, Arm + dNow * 18f, Arm + dNow * Reach, width))
            return true;

        float aMid = SwingAngleAt(Math.Max(0f, prog - 0.08f));
        Vector2 dMid = aMid.ToRotationVector2();
        return Targeting.Hits(targetHitbox, Arm + dMid * 18f, Arm + dMid * Reach, width);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (IsThrust)
            modifiers.ArmorPenetration += 8;
        else if (IsOathSever)
            modifiers.ArmorPenetration += 14;
        modifiers.HitDirectionOverride = Facing;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(ModContent.BuffType<ChainsawBleed>(), IsOathSever ? 240 : 150);
        if (IsOathSever)
            target.AddBuff(BuffID.OnFire3, 210);

        if (!Main.dedServ)
        {
            Vector2 at = target.Hitbox.ClosestPointInRect(Projectile.Center);
            ArsenalFx.DirectionalSparks(at, Projectile.velocity, DustID.GoldFlame, IsOathSever ? 10 : 6, 5.4f, 0.7f, 1.15f);
            BattleEffects.Kick(at, IsOathSever ? 2.8f : 1.5f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;

        float prog = Progress;
        float angle = SwingAngleAt(prog);
        Vector2 dir = angle.ToRotationVector2();

        // 1. Step-specific motion VFX (Impale thrust cone vs Crescent Slash Ribbon)
        if (IsThrust)
        {
            if (prog is >= 0.18f and <= 0.76f)
            {
                float thrustAlpha = MathF.Sin(Math.Clamp((prog - 0.18f) / 0.58f, 0f, 1f) * MathHelper.Pi);
                float ext = ThrustExtendAt(prog);
                Vector2 tip = Arm + dir * (Reach - 20f + ext);
                Vector2 basePt = Arm + dir * (38f + ext * 0.45f);
                Vector2 perp = new(-dir.Y, dir.X);
                float flash = BattleEffects.Flash;

                ArsenalFx.PixelLine(basePt, tip, TrophyArt.InkDark * (0.85f * thrustAlpha), 14f);
                ArsenalFx.PixelLine(basePt, tip, TrophyArt.OathGoldDark * (0.92f * thrustAlpha), 10f);
                ArsenalFx.PixelLine(basePt + dir * 10f, tip, TrophyArt.OathGoldBright * (thrustAlpha * (0.72f + 0.28f * flash)), 6f);
                ArsenalFx.PixelLine(basePt + dir * 18f, tip + dir * 6f, TrophyArt.OathCore * (thrustAlpha * flash), 2f);

                // Winged shock-chevrons flanking the spearhead
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector2 wing = tip - dir * 24f + perp * (s * 16f);
                    ArsenalFx.PixelLine(tip, wing, TrophyArt.OathSteel * (0.88f * thrustAlpha), 4f);
                }
            }
        }
        else if (prog >= 0.14f)
        {
            float fade = prog <= 0.72f ? 1f : Math.Clamp(1f - (prog - 0.72f) / 0.28f, 0f, 1f);
            float tailProg = Math.Max(0.14f, prog - (IsOathSever ? 0.36f : 0.28f));
            Color outer = IsOathSever ? TrophyArt.OathSealRed : TrophyArt.OathIronDark;
            Color mid = IsOathSever ? TrophyArt.OathGoldBright : TrophyArt.OathGoldDark;
            Color core = IsOathSever ? TrophyArt.OathCore : TrophyArt.OathSteel;

            ArsenalFx.SlashRibbon(Arm, Reach - 12f, IsOathSever ? 16f : 11f,
                SwingAngleAt(tailProg), SwingAngleAt(Math.Min(0.84f, prog)), outer, mid, core, 12, fade * 0.94f, serrated: false);
        }

        float offset = IsThrust ? ThrustExtendAt(prog) : 0f;
        Color bladeTint = Color.Lerp(lightColor, IsOathSever ? TrophyArt.OathGoldBright : TrophyArt.OathSteel,
            IsOathSever ? 0.48f : 0.26f);
        ArmorySprites.Strike(107, Arm + dir * (40f + offset), angle, Facing < 0,
            bladeTint, IsOathSever ? 1.18f : 1.08f, center: true);

        // Trailing crimson purity seal at the glaive neck
        Vector2 neck = Arm + dir * (46f + offset);
        Vector2 perpN = new(-dir.Y, dir.X);
        ArsenalFx.PixelLine(neck, neck - dir * 12f + perpN * (Facing * 8f), TrophyArt.OathSealRed, 2f);
        return false;
    }
}

/// <summary>
/// Returning boomerang throw for OathGlaive with Apex Hover Spin and mid-flight Snap Recall.
/// ai[0]: 0 = outbound, 1 = apex hover spin (10 ticks), 2 = normal return, 3 = snap-recalled return
/// ai[1]: phase tick counter
/// ai[2]: max outbound reach in pixels
/// </summary>
public sealed class OathGlaiveThrowProj : ModProjectile
{
    private const float MinSurgeThrowDist = 120f;

    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/StormLance";

    private int Phase => (int)Projectile.ai[0];
    private bool IsRecalled => Phase == 3;
    private Vector2 _launchPos;
    private float _peakDist;
    private float _spinDir = 1f;
    private bool _hitValidEnemy;
    private bool _forfeitedSurge;
    private bool _remoteTileStopped;
    private int _lastVisualPhase = -1;

    public override void SetStaticDefaults() => BattleEffects.History(Type, 9);

    public override void SetDefaults()
    {
        Projectile.width = 42;
        Projectile.height = 42;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 240;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
        Projectile.ArmorPenetration = 16;
    }

    public override bool TileCollideStyle(ref int width, ref int height, ref bool fallThrough, ref Vector2 hitboxCenterFrac)
    {
        // Compact terrain collider prevents horizontal throws from snagging on flat/sloped floors
        width = 14;
        height = 14;
        fallThrough = true;
        return true;
    }

    public override bool? CanDamage()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.HeldItem?.ModItem is not OathGlaive)
            return false;
        return null;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Phase != 0)
            return false;

        // Stop cleanly on first tile contact so it never bounces repeatedly or drifts into terrain
        Projectile.tileCollide = false;
        Projectile.velocity = Vector2.Zero;

        if (Projectile.owner == Main.myPlayer)
        {
            Projectile.ai[0] = 1f;
            Projectile.ai[1] = 0f;
            Projectile.netUpdate = true;
            _lastVisualPhase = 1;

            BattleEffects.Play("Strike", Projectile.Center, 0.56f, 0.16f, 3);
            ArsenalFx.DirectionalSparks(Projectile.Center, -oldVelocity, DustID.GoldFlame, 8, 4.8f, 1.0f, 1.05f);
        }
        else
        {
            _remoteTileStopped = true;
        }

        return false;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 1900f * 1900f)
        {
            Projectile.Kill();
            return;
        }

        bool isOwner = Projectile.owner == Main.myPlayer;
        if (Projectile.localAI[0] == 0f)
        {
            _launchPos = Projectile.Center;
            _spinDir = Projectile.velocity.X < 0f ? -1f : 1f;
            _lastVisualPhase = Phase;
        }

        Projectile.localAI[0]++;
        Projectile.ai[1]++;

        // Sync audiovisual phase cues on remote clients without mutating authoritative state
        if (!Main.dedServ && !isOwner && _lastVisualPhase != Phase)
        {
            if (Phase == 1)
            {
                BattleEffects.Play("Cleave", Projectile.Center, 0.42f, 0.28f, 2);
            }
            else if (Phase == 2)
            {
                BattleEffects.Play("Rush", Projectile.Center, 0.46f, 0.12f, 2);
            }
            else if (Phase == 3)
            {
                BattleEffects.Play("Honours", owner.Center, 0.40f, 0.24f, 2);
                BattleEffects.Play("Rush", Projectile.Center, 0.50f, 0.14f, 2);
                ArsenalFx.DirectionalSparks(Projectile.Center, owner.MountedCenter - Projectile.Center, DustID.GoldFlame, 6, 4.8f, 0.5f, 1.1f);
            }
            _lastVisualPhase = Phase;
        }

        // High-speed whirling spin
        float spinRate = IsRecalled ? 0.62f : Phase == 1 ? 0.56f : 0.44f;
        Projectile.rotation += spinRate * _spinDir;

        // Switching away from OathGlaive forfeits Oath Surge and immediately recalls the blade back
        if (isOwner && owner.HeldItem?.ModItem is not OathGlaive)
        {
            _forfeitedSurge = true;
            if (Phase < 2)
            {
                Projectile.ai[0] = 2f;
                Projectile.ai[1] = 0f;
                Projectile.tileCollide = false;
                Projectile.netUpdate = true;
                _lastVisualPhase = 2;
            }
        }

        if (Phase == 0)
        {
            Projectile.tileCollide = !_remoteTileStopped;
            float distFromLaunch = Projectile.Center.Distance(_launchPos);
            if (distFromLaunch > _peakDist)
                _peakDist = distFromLaunch;

            if (Projectile.ai[1] >= 18f)
                Projectile.velocity *= 0.92f;

            if (isOwner)
            {
                float maxDist = MathF.Max(180f, Projectile.ai[2]);
                if (distFromLaunch >= maxDist || Projectile.ai[1] >= 24f || Projectile.velocity.LengthSquared() < 25f)
                {
                    Projectile.ai[0] = 1f;
                    Projectile.ai[1] = 0f;
                    Projectile.velocity *= 0.18f;
                    Projectile.tileCollide = false;
                    Projectile.netUpdate = true;
                    _lastVisualPhase = 1;
                    BattleEffects.Play("Cleave", Projectile.Center, 0.46f, 0.28f, 2);
                }
            }
        }
        else if (Phase == 1)
        {
            // Apex Hover Spin (10 ticks) carving a golden halo before return
            Projectile.tileCollide = false;
            Projectile.velocity *= 0.84f;
            if (isOwner && Projectile.ai[1] >= 10f)
            {
                Projectile.ai[0] = 2f;
                Projectile.ai[1] = 0f;
                Projectile.netUpdate = true;
                _lastVisualPhase = 2;
                BattleEffects.Play("Rush", Projectile.Center, 0.50f, 0.12f, 2);
            }
        }
        else
        {
            // Return (Phase 2) or High-Speed Snap Recall (Phase 3)
            Projectile.tileCollide = false;
            Vector2 toOwner = owner.MountedCenter - Projectile.Center;
            float dist = toOwner.Length();
            if (dist <= 38f)
            {
                if (isOwner)
                {
                    bool holdingGlaive = owner.HeldItem?.ModItem is OathGlaive;
                    bool qualifiedForSurge = holdingGlaive && !_forfeitedSurge &&
                        (_peakDist >= MinSurgeThrowDist || _hitValidEnemy);
                    if (qualifiedForSurge)
                    {
                        owner.GetModPlayer<TrophyPlayer>().GrantOathSurge();
                        // Trim leftover throw/recall animation so Oath Sever is immediately usable on catch
                        if (owner.itemAnimation > 2) owner.itemAnimation = 2;
                        if (owner.itemTime > 2) owner.itemTime = 2;
                        BattleEffects.Play("Ready", owner.MountedCenter, 0.52f, 0.18f, 2);
                        BattleEffects.Burst(owner.MountedCenter, TrophyArt.OathGoldBright, 10, 4.4f);
                    }
                    else if (holdingGlaive)
                    {
                        BattleEffects.Play("Cleave", owner.MountedCenter, 0.26f, 0.36f, 2);
                    }
                    Projectile.Kill();
                    return;
                }

                // Server & remote clients never prematurely kill: wait cleanly for owner's KillProjectile
                Projectile.velocity = toOwner * 0.5f;
            }
            else
            {
                float targetSpeed = IsRecalled ? 27f : 21.5f;
                float accel = IsRecalled ? 0.34f : 0.22f;
                Vector2 desired = (toOwner / dist) * targetSpeed;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, accel);
            }
        }

        if (!Main.dedServ)
        {
            float flash = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.82f * flash, 0.64f * flash, 0.24f * flash);
            if (Main.rand.NextBool(BattleEffects.Reduced ? 4 : 2))
            {
                int dust = IsRecalled ? DustID.GoldFlame : DustID.Enchanted_Gold;
                ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, dust, 1, 2.8f, 0.9f, 1.0f);
            }
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float mult = Phase switch
        {
            1 => 0.80f,
            2 => 1.20f,
            3 => 1.35f,
            _ => 0.95f
        };
        modifiers.SourceDamage *= mult;
        if (IsRecalled)
            modifiers.ArmorPenetration += 10;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Projectile.owner == Main.myPlayer && !target.friendly &&
            (target.type == NPCID.TargetDummy || target.lifeMax > 5))
        {
            _hitValidEnemy = true;
        }

        target.AddBuff(BuffID.OnFire3, 180);
        target.AddBuff(ModContent.BuffType<ChainsawBleed>(), 150);
        if (!Main.dedServ)
        {
            ArsenalFx.DirectionalSparks(target.Center, Projectile.velocity, DustID.GoldFlame, IsRecalled ? 9 : 6, 5.2f, 0.8f, 1.1f);
            BattleEffects.Kick(target.Center, IsRecalled ? 2.4f : 1.4f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;

        Vector2 center = ArsenalFx.Snap2(Projectile.Center);
        float flash = BattleEffects.Flash;
        Player owner = Main.player[Projectile.owner];

        // Golden oath tether straight to owner during Snap Recall
        if (IsRecalled && owner.active && !owner.dead)
        {
            ArsenalFx.PixelLine(owner.MountedCenter, center, TrophyArt.OathGoldDark * 0.72f, 6f);
            ArsenalFx.PixelLine(owner.MountedCenter, center, TrophyArt.OathGoldBright * (0.90f * flash), 2f);
        }

        // Motion trail along oldPos
        Color trailCol = IsRecalled ? TrophyArt.OathGoldBright : TrophyArt.OathGoldDark;
        BattleEffects.Trail(Projectile, trailCol, IsRecalled ? 10f : 7f);

        // Twin-crescent spinning blade aura
        float r = IsRecalled ? 32f : 28f;
        ArsenalFx.ShockRing(center, r, TrophyArt.OathIronDark, IsRecalled ? TrophyArt.OathCore : TrophyArt.OathGoldBright, 4f, 16, 0.85f);
        for (int i = 0; i < 2; i++)
        {
            float a = Projectile.rotation + i * MathHelper.Pi;
            ArsenalFx.SlashRibbon(center, r - 4f, 8f, a - 1.05f, a + 0.35f,
                TrophyArt.OathSealRed, TrophyArt.OathGoldBright, TrophyArt.OathCore, 6, 0.90f);
        }

        ArmorySprites.Strike(107, center, Projectile.rotation, false,
            Color.Lerp(lightColor, TrophyArt.OathGoldBright, IsRecalled ? .55f : .32f), .96f, center: true);
        return false;
    }
}

/// <summary>
/// Golden crescent energy wave unleashed by Catch-Empowered Oath Sever.
/// </summary>
public sealed class OathWaveProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/PowerSword";

    public override void SetDefaults()
    {
        Projectile.width = 20;
        Projectile.height = 20;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 4;
        Projectile.timeLeft = 20;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 24;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
        {
            float flash = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.92f * flash, 0.72f * flash, 0.24f * flash);
            if (Main.rand.NextBool(BattleEffects.Reduced ? 4 : 2))
                ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.GoldFlame, 1, 2.5f, 0.6f, 0.95f);
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 perp = Projectile.velocity.SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2) * 32f;
        return Targeting.Hits(targetHitbox, Projectile.Center - perp, Projectile.Center + perp, 16f)
            && Collision.CanHitLine(Projectile.Center, 2, 2, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.OnFire3, 180);
        ArsenalFx.DirectionalSparks(target.Center, Projectile.velocity, DustID.GoldFlame, 5, 4.4f, 0.7f, 1.0f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = Math.Clamp(Projectile.timeLeft / 10f, 0f, 1f);
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float rot = dir.ToRotation();
        Vector2 pivot = Projectile.Center - dir * 24f;
        ArsenalFx.SlashRibbon(pivot, 36f, 10f, rot - 0.92f, rot + 0.92f,
            TrophyArt.OathSealRed, TrophyArt.OathGoldBright, TrophyArt.OathCore, 10, fade * 0.95f);
        return false;
    }
}
