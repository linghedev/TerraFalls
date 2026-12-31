using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Chapters;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Counterplay;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Oaths;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Weapons;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Per-player transient state, cooldowns, guard/parry window, tile-safe lunge steps,
/// and active deployable tracking for the Veterans 2nd-action weapon upgrades.
/// Zero persistent save pollution; resets cleanly on death, respawn, and world entry.
/// </summary>
public sealed class VeteransPlayer : ModPlayer
{
    public const int LasHotshotCooldownMax = 180;      // 3.0s
    public const int GaussArcCooldownMax = 240;        // 4.0s
    public const int MeltaLanceCooldownMax = 270;      // 4.5s
    public const int SonicPulseCooldownMax = 210;      // 3.5s
    public const int WarpRiftCooldownMax = 300;        // 5.0s
    public const int PowerGuardCooldownMax = 210;      // 3.5s (1.75s on timed parry)
    public const int ChainaxeRushCooldownMax = 210;    // 3.5s (1.4s on valid execute kill)
    public const int StormVaultCooldownMax = 270;      // 4.5s

    // Independent per-weapon RMB cooldowns
    public int LasCooldown;
    public int GaussCooldown;
    public int MeltaCooldown;
    public int SonicCooldown;
    public int WarpCooldown;
    public int PowerGuardCooldown;
    public int ChainaxeCooldown;
    public int StormVaultCooldown;

    // Visual recovery / vent cues (client feedback)
    public int LasVentTicks;
    public int MeltaHeatGlowTicks;

    // PowerSword Disruption Guard & Riposte state
    public int PowerGuardTicks;
    public int PowerGuardFacing = 1;
    public bool PowerParryTriggered;
    public Vector2 PowerParryAim;

    // Tile-safe movement impulse for Chainaxe lunge / StormLance vault / PowerSword riposte
    public int StepTicks;
    public Vector2 StepVelocity;
    public bool StepFallThrough;
    public int FallGraceTicks;

    // Cached owned active deployable projectile indices (O(1) synergy lookup, validated before use)
    public int ActiveWarpRiftProj = -1;
    public int ActiveStormSpireProj = -1;
    public int ActiveMeltaSlagProj = -1;

    // Debuff flags set by VeteransBuffs
    public bool WarpStrained;
    public bool RecklessMomentum;

    public bool IsPowerGuarding => PowerGuardTicks > 0;

    public void BeginStep(Vector2 velocity, int ticks, bool fallThrough = false, int fallGrace = 30)
    {
        StepVelocity = velocity;
        StepTicks = ticks;
        StepFallThrough = fallThrough;
        FallGraceTicks = Math.Max(FallGraceTicks, fallGrace);
        Player.fallStart = (int)(Player.position.Y / 16f);
    }

    public void StartPowerGuard(int ticks, int facing)
    {
        PowerGuardTicks = ticks;
        PowerGuardFacing = facing < 0 ? -1 : 1;
        PowerParryTriggered = false;
        PowerParryAim = Vector2.UnitX * PowerGuardFacing;
    }

    public bool ConsumePowerParry(out Vector2 riposteDir)
    {
        if (!PowerParryTriggered)
        {
            riposteDir = Vector2.UnitX * PowerGuardFacing;
            return false;
        }

        PowerParryTriggered = false;
        PowerGuardTicks = 0;
        riposteDir = PowerParryAim.SafeNormalize(Vector2.UnitX * PowerGuardFacing);
        return true;
    }

    public Projectile GetActiveWarpRift()
    {
        int type = ModContent.ProjectileType<VeteransWarpRiftProj>();
        if ((uint)ActiveWarpRiftProj < Main.maxProjectiles)
        {
            Projectile p = Main.projectile[ActiveWarpRiftProj];
            if (p.active && p.owner == Player.whoAmI && p.type == type)
                return p;
        }
        ActiveWarpRiftProj = -1;
        return null;
    }

    public Projectile GetActiveStormSpire()
    {
        int type = ModContent.ProjectileType<VeteransStormSpireProj>();
        if ((uint)ActiveStormSpireProj < Main.maxProjectiles)
        {
            Projectile p = Main.projectile[ActiveStormSpireProj];
            if (p.active && p.owner == Player.whoAmI && p.type == type)
                return p;
        }
        ActiveStormSpireProj = -1;
        return null;
    }

    public Projectile GetActiveMeltaSlag()
    {
        int type = ModContent.ProjectileType<VeteransMeltaSlagProj>();
        if ((uint)ActiveMeltaSlagProj < Main.maxProjectiles)
        {
            Projectile p = Main.projectile[ActiveMeltaSlagProj];
            if (p.active && p.owner == Player.whoAmI && p.type == type)
                return p;
        }
        ActiveMeltaSlagProj = -1;
        return null;
    }

    public override void ResetEffects()
    {
        WarpStrained = false;
        RecklessMomentum = false;

        if (FallGraceTicks > 0)
            Player.noFallDmg = true;

        if (PowerGuardTicks > 0)
            Player.noKnockback = true;
    }

    public override void PreUpdateMovement()
    {
        if (!Player.active || Player.dead || Player.ghost)
        {
            StepTicks = 0;
            return;
        }

        if (StepTicks > 0)
        {
            StepTicks--;
            if (Player.mount.Active || Player.grappling[0] >= 0 || Player.CCed
                || Player.GetModPlayer<WalkerPilot>().Model != Order.None)
            {
                StepTicks = 0;
                return;
            }

            if (Player.whoAmI == Main.myPlayer)
            {
                Vector2 safe = VeteransUtil.SafeVelocity(Player, StepVelocity, StepFallThrough);
                Player.velocity = safe;
                if (StepTicks > 1)
                    Player.gravity = 0f;
                else
                    Player.velocity *= 0.65f;
                Player.fallStart = (int)(Player.position.Y / 16f);
            }
        }
    }

    public override void PostUpdate()
    {
        if (!Player.active || Player.dead)
        {
            ResetTransient();
            return;
        }

        ModItem held = Player.HeldItem?.ModItem;

        TickCooldown(ref LasCooldown, held is Lasgun, DustID.RedTorch);
        TickCooldown(ref GaussCooldown, held is GaussFlayer, DustID.GreenTorch);
        TickCooldown(ref MeltaCooldown, held is Meltagun, DustID.Torch);
        TickCooldown(ref SonicCooldown, held is SonicBlaster, DustID.PinkTorch);
        TickCooldown(ref WarpCooldown, held is WarpStaff, DustID.PurpleTorch);
        TickCooldown(ref PowerGuardCooldown, held is PowerSword, DustID.Electric);
        TickCooldown(ref ChainaxeCooldown, held is Chainaxe, DustID.Blood);
        TickCooldown(ref StormVaultCooldown, held is StormLance, DustID.PurpleTorch);

        if (LasVentTicks > 0)
        {
            LasVentTicks--;
            if (!Main.dedServ && held is Lasgun && LasVentTicks % (BattleEffects.Reduced ? 6 : 3) == 0)
            {
                Vector2 vent = Player.MountedCenter + new Vector2(Player.direction * 14f, -4f * Player.gravDir);
                ArsenalFx.DirectionalSparks(vent, -Vector2.UnitY * Player.gravDir, DustID.Smoke, 1, 1.8f, 0.45f, 0.85f);
            }
        }

        if (MeltaHeatGlowTicks > 0)
        {
            MeltaHeatGlowTicks--;
            if (!Main.dedServ && held is Meltagun && MeltaHeatGlowTicks % (BattleEffects.Reduced ? 8 : 4) == 0)
            {
                Vector2 vent = Player.MountedCenter + new Vector2(Player.direction * 12f, -2f * Player.gravDir);
                ArsenalFx.DirectionalSparks(vent, -Vector2.UnitY * Player.gravDir, DustID.Torch, 1, 2.2f, 0.5f, 0.85f);
            }
        }

        if (PowerGuardTicks > 0)
        {
            PowerGuardTicks--;
            if (held is not PowerSword || Player.CCed || Player.noItems)
                PowerGuardTicks = 0;
        }

        if (FallGraceTicks > 0)
            FallGraceTicks--;

        // Validate cached deployable indices lazily
        if (ActiveWarpRiftProj >= 0) GetActiveWarpRift();
        if (ActiveStormSpireProj >= 0) GetActiveStormSpire();
        if (ActiveMeltaSlagProj >= 0) GetActiveMeltaSlag();
    }

    private void TickCooldown(ref int cd, bool holdingOwnerWeapon, int readyDust)
    {
        if (cd <= 0) return;
        cd--;
        if (cd == 0 && holdingOwnerWeapon && Player.whoAmI == Main.myPlayer && !Main.dedServ)
        {
            BattleEffects.Play("Ready", Player.Center, 0.30f, 0.24f, 1);
            ArsenalFx.DirectionalSparks(Player.MountedCenter, -Vector2.UnitY, readyDust, 4, 2.2f, 0.85f, 0.85f);
        }
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (PowerGuardTicks <= 0 || Player.dead || Player.CCed || modifiers.PvP)
            return;
        if (!CounterplayPlayer.IsEnemyCombatAttack(modifiers.DamageSource))
            return;

        // Disruption Field Guard: 45% DR, nullified knockback, and immediate Parry Riposte trigger
        modifiers.FinalDamage *= 0.55f;
        modifiers.Knockback *= 0f;

        Vector2 attackerPos = Player.MountedCenter + Vector2.UnitX * (PowerGuardFacing * 90f);
        if (modifiers.DamageSource.TryGetCausingEntity(out Entity causer) && causer != null)
            attackerPos = causer.Center;

        PowerParryAim = (attackerPos - Player.MountedCenter).SafeNormalize(Vector2.UnitX * PowerGuardFacing);
        PowerParryTriggered = true;
        PowerGuardTicks = 0;
    }

    public override void UpdateDead() => ResetTransient();
    public override void OnRespawn() => ResetTransient();
    public override void OnEnterWorld() => ResetTransient();

    private void ResetTransient()
    {
        LasCooldown = 0;
        GaussCooldown = 0;
        MeltaCooldown = 0;
        SonicCooldown = 0;
        WarpCooldown = 0;
        PowerGuardCooldown = 0;
        ChainaxeCooldown = 0;
        StormVaultCooldown = 0;
        LasVentTicks = 0;
        MeltaHeatGlowTicks = 0;
        PowerGuardTicks = 0;
        PowerParryTriggered = false;
        StepTicks = 0;
        StepVelocity = Vector2.Zero;
        FallGraceTicks = 0;
        ActiveWarpRiftProj = -1;
        ActiveStormSpireProj = -1;
        ActiveMeltaSlagProj = -1;
    }
}

/// <summary>
/// Tracks weapon-specific debuffs applied by Veterans alternate attacks on NPCs.
/// </summary>
public sealed class VeteransGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;

    public bool GaussRift;
    public bool DiscordFracture;

    public override void ResetEffects(NPC npc)
    {
        GaussRift = false;
        DiscordFracture = false;
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (GaussRift)
            modifiers.Defense.Flat -= 12f;

        if (DiscordFracture)
        {
            modifiers.Defense.Flat -= 10f;
            modifiers.FinalDamage *= 1.12f;
        }
    }

    public override void UpdateLifeRegen(NPC npc, ref int damage)
    {
        if (GaussRift)
        {
            if (npc.lifeRegen > 0) npc.lifeRegen = 0;
            npc.lifeRegen -= 28; // 14 dps molecular flay
            if (damage < 4) damage = 4;
        }
    }

    public override void DrawEffects(NPC npc, ref Color drawColor)
    {
        if (Main.dedServ) return;

        if (GaussRift && Main.rand.NextBool(BattleEffects.Reduced ? 7 : 4))
        {
            var d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.GreenTorch, 0f, -0.8f, 60, default, 0.95f);
            d.noGravity = true;
            d.noLight = BattleEffects.Reduced;
        }

        if (DiscordFracture && Main.rand.NextBool(BattleEffects.Reduced ? 7 : 4))
        {
            var d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.PinkTorch,
                Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-1.2f, 1.2f), 60, default, 0.95f);
            d.noGravity = true;
            d.noLight = BattleEffects.Reduced;
        }
    }
}

/// <summary>
/// Zero-scan O(1) synergy bridge connecting existing LMB projectiles (Warp FieldRay & StormNova)
/// with the owner's active Veterans deployables (Warp Rift & Storm Conduit Spire).
/// </summary>
public sealed class VeteransSynergyGlobalProj : GlobalProjectile
{
    public override bool InstancePerEntity => true;

    private bool _fedWarpRift;

    public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) =>
        entity.type == ModContent.ProjectileType<FieldRay>()
        || entity.type == ModContent.ProjectileType<StormNova>();

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (projectile.owner != Main.myPlayer)
            return;
        if (projectile.type != ModContent.ProjectileType<StormNova>())
            return;

        Player owner = Main.player[projectile.owner];
        if (!owner.active || owner.dead)
            return;

        Projectile spire = owner.GetModPlayer<VeteransPlayer>().GetActiveStormSpire();
        if (spire != null && spire.Center.DistanceSQ(projectile.Center) <= 460f * 460f)
        {
            // Trigger conduit sky-bolt from the planted Storm Spire
            if (spire.ModProjectile is VeteransStormSpireProj spireProj)
                spireProj.TriggerConduitStrike(projectile.Center);
        }
    }

    public override void PostAI(Projectile projectile)
    {
        if (_fedWarpRift || projectile.owner != Main.myPlayer)
            return;
        if (projectile.type != ModContent.ProjectileType<FieldRay>())
            return;

        RayKind kind = (RayKind)(int)projectile.ai[0];
        if (kind is not (RayKind.Warp or RayKind.Ember))
            return;

        Player owner = Main.player[projectile.owner];
        if (!owner.active || owner.dead)
            return;

        Projectile rift = owner.GetModPlayer<VeteransPlayer>().GetActiveWarpRift();
        if (rift != null && rift.Center.DistanceSQ(projectile.Center) <= 68f * 68f)
        {
            _fedWarpRift = true;
            if (rift.ai[1] < 3f)
            {
                rift.ai[1] += 1f;
                rift.timeLeft = Math.Min(200, rift.timeLeft + 18);
                rift.netUpdate = true;

                if (!Main.dedServ)
                {
                    BattleEffects.Play("Ready", rift.Center, 0.44f, 0.16f + rift.ai[1] * 0.08f, 2);
                    BattleEffects.Burst(rift.Center, new Color(148, 247, 255), 8, 4.2f);
                }
            }
        }
    }
}

/// <summary>
/// Subtle 2px pixel-snapped player-attached tells for active Veterans risks/states
/// (Lasgun thermal gauge, Warp Strain violet halo, Chainaxe Reckless embers).
/// </summary>
public sealed class VeteransHudLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (Main.dedServ || drawInfo.shadow != 0f) return false;
        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead) return false;
        var vp = p.GetModPlayer<VeteransPlayer>();
        return vp.LasVentTicks > 0 || vp.WarpStrained || vp.RecklessMomentum;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var vp = p.GetModPlayer<VeteransPlayer>();
        float flash = BattleEffects.Flash;
        Vector2 top = ArsenalFx.Snap2(p.Top - new Vector2(0f, 14f));

        if (vp.LasVentTicks > 0 && p.HeldItem?.ModItem is Lasgun)
        {
            float ratio = Math.Clamp(vp.LasVentTicks / 24f, 0f, 1f);
            AddPixelBar(drawInfo.DrawDataCache, top, ratio, new Color(251, 57, 75), new Color(255, 224, 142), 14f);
        }

        if (vp.WarpStrained)
        {
            float pulse = 0.55f + 0.45f * MathF.Sin(Main.GameUpdateCount * 0.22f);
            Color col = new Color(158, 90, 255) * (0.65f * pulse * flash);
            AddCornerPip(drawInfo.DrawDataCache, p.MountedCenter + new Vector2(-18f, -14f), col);
            AddCornerPip(drawInfo.DrawDataCache, p.MountedCenter + new Vector2(18f, -14f), col);
        }

        if (vp.RecklessMomentum)
        {
            float pulse = 0.60f + 0.40f * MathF.Sin(Main.GameUpdateCount * 0.30f);
            Color col = new Color(236, 62, 48) * (0.75f * pulse * flash);
            AddCornerPip(drawInfo.DrawDataCache, p.MountedCenter + new Vector2(-16f, 12f), col);
            AddCornerPip(drawInfo.DrawDataCache, p.MountedCenter + new Vector2(16f, 12f), col);
        }
    }

    private static void AddPixelBar(List<DrawData> cache, Vector2 center, float ratio, Color fill, Color hot, float halfW)
    {
        Vector2 c = ArsenalFx.Snap2(center) - Main.screenPosition;
        Texture2D px = TextureAssets.MagicPixel.Value;
        cache.Add(new DrawData(px, c, new Rectangle(0, 0, 1, 1), ArsenalFx.InkDark, 0f,
            new Vector2(0.5f, 0.5f), new Vector2(halfW * 2f + 4f, 6f), SpriteEffects.None, 0));
        float fillW = MathF.Round(halfW * 2f * ratio * 0.5f) * 2f;
        if (fillW >= 2f)
        {
            Vector2 left = c - new Vector2(halfW, 0f);
            cache.Add(new DrawData(px, left, new Rectangle(0, 0, 1, 1), ratio > 0.65f ? hot : fill, 0f,
                new Vector2(0f, 0.5f), new Vector2(fillW, 2f), SpriteEffects.None, 0));
        }
    }

    private static void AddCornerPip(List<DrawData> cache, Vector2 worldPos, Color color)
    {
        Vector2 p = ArsenalFx.Snap2(worldPos) - Main.screenPosition;
        Texture2D px = TextureAssets.MagicPixel.Value;
        cache.Add(new DrawData(px, p, new Rectangle(0, 0, 1, 1), ArsenalFx.InkDark * (color.A / 255f), 0f,
            new Vector2(0.5f, 0.5f), new Vector2(6f, 6f), SpriteEffects.None, 0));
        cache.Add(new DrawData(px, p, new Rectangle(0, 0, 1, 1), color, 0f,
            new Vector2(0.5f, 0.5f), new Vector2(2f, 2f), SpriteEffects.None, 0));
    }
}

public sealed class VeteransGaussRiftDebuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/PlasmaOverheat";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(NPC npc, ref int buffIndex)
    {
        npc.GetGlobalNPC<VeteransGlobalNPC>().GaussRift = true;
    }
}

public sealed class VeteransDiscordDebuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/ChainsawBleed";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(NPC npc, ref int buffIndex)
    {
        npc.GetGlobalNPC<VeteransGlobalNPC>().DiscordFracture = true;
    }
}

public sealed class VeteransWarpStrainDebuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/PlasmaOverheat";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.statDefense -= 6;
        player.GetModPlayer<VeteransPlayer>().WarpStrained = true;
    }
}

public sealed class VeteransRecklessDebuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/ChainsawBleed";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.statDefense -= 8;
        player.GetAttackSpeed(DamageClass.Melee) += 0.10f;
        player.GetModPlayer<VeteransPlayer>().RecklessMomentum = true;
    }
}

/// <summary>
/// Shared targeting, practice-safety, movement, and tooltip utilities for the Veterans module.
/// </summary>
internal static class VeteransUtil
{
    internal static int ActiveTrial =>
        Main.netMode == NetmodeID.SinglePlayer && ProvingGround.Range != null ? ProvingGround.Range.Trial : 0;

    internal static bool CanTargetNpc(NPC npc, bool allowDummy = true)
    {
        if (npc == null || !npc.active || npc.life <= 0)
            return false;
        if (npc.friendly || npc.townNPC || npc.dontTakeDamage)
            return false;
        if (npc.CountsAsACritter || NPCID.Sets.CountsAsCritter[npc.type])
            return false;
        if (npc.type == NPCID.TargetDummy)
            return allowDummy;
        if (npc.immortal)
            return false;
        if (npc.damage <= 0 && npc.lifeMax <= 5)
            return false;

        int trial = ActiveTrial;
        if (trial != 0 && npc.TryGetGlobalNPC<BattleOrigin>(out var origin) && origin.Trial != trial)
            return false;

        return true;
    }

    internal static bool IsPracticeOrDebug(Player owner)
    {
        if (owner == null || !owner.active)
            return true;
        if (ActiveTrial != 0)
            return true;
        if (ChapterWorld.World != null && ChapterWorld.World.Active && ChapterWorld.World.Scene.Practice)
            return true;
        return OathValidator.IsDebugOrTrialBlocked(owner);
    }

    /// <summary>
    /// Strict reward gate: never grants cooldown refunds, buffs, or procs from target dummies,
    /// statue spawns, critters, proving ground trials, or practice mode.
    /// </summary>
    internal static bool IsValidRewardTarget(Player owner, NPC target)
    {
        if (IsPracticeOrDebug(owner) || target == null)
            return false;
        if (target.friendly || target.townNPC || target.immortal)
            return false;
        if (target.type == NPCID.TargetDummy || target.SpawnedFromStatue || target.lifeMax <= 5)
            return false;
        if (target.CountsAsACritter || NPCID.Sets.CountsAsCritter[target.type])
            return false;
        if (target.TryGetGlobalNPC<BattleOrigin>(out var origin) && (origin.Test || origin.Trial != 0))
            return false;
        return true;
    }

    internal static Vector2 SafeVelocity(Player player, Vector2 desired, bool fallThrough = false)
    {
        float len = desired.Length();
        if (len > 15.2f)
            desired *= 15.2f / len;
        return Collision.TileCollision(player.position, desired, player.width, player.height,
            fallThrough, fallThrough, (int)player.gravDir);
    }

    internal static Vector2 FindGroundPoint(Vector2 start, int maxDepthPx = 112)
    {
        for (int dy = -12; dy <= maxDepthPx; dy += 4)
        {
            Vector2 probe = new(start.X, start.Y + dy);
            if (Collision.SolidCollision(probe - new Vector2(6f, 0f), 12, 8, acceptTopSurfaces: true))
                return probe;
        }
        return start;
    }

    internal static int FindNearestNpc(Vector2 origin, float maxRange, int excludeNpc = -1, bool requireLos = true)
    {
        int best = -1;
        float bestScore = maxRange * maxRange;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.whoAmI == excludeNpc || !CanTargetNpc(npc))
                continue;
            float dSq = Vector2.DistanceSquared(origin, npc.Center);
            if (dSq >= maxRange * maxRange)
                continue;
            if (requireLos && !Collision.CanHitLine(origin, 2, 2, npc.position, npc.width, npc.height))
                continue;
            float score = npc.type == NPCID.TargetDummy ? dSq * 1.8f : dSq;
            if (score < bestScore)
            {
                bestScore = score;
                best = npc.whoAmI;
            }
        }
        return best;
    }

    internal static void AppendAltTooltips(
        Mod mod,
        List<TooltipLine> tooltips,
        string hintKey,
        Color accentColor,
        int cooldownTicks,
        string activeStatusKey = null,
        params object[] activeArgs)
    {
        if (Main.dedServ) return;

        int insertAt = tooltips.Count;
        for (int i = tooltips.Count - 1; i >= 0; i--)
        {
            if (tooltips[i].Mod == "Terraria" && tooltips[i].Name.StartsWith("Tooltip", StringComparison.Ordinal))
            {
                insertAt = i + 1;
                break;
            }
        }

        string hint = Words.Text(hintKey);
        tooltips.Insert(insertAt, new TooltipLine(mod, "VeteransAltHint", hint) { OverrideColor = accentColor });

        if (Main.gameMenu || !Main.LocalPlayer.active)
            return;

        string status;
        Color statusColor;
        if (!string.IsNullOrEmpty(activeStatusKey))
        {
            status = Words.Text(activeStatusKey, activeArgs);
            statusColor = accentColor;
        }
        else if (cooldownTicks > 0)
        {
            status = Words.Text("Ascension.Veterans.Status.Cooldown", cooldownTicks / 60f);
            statusColor = new Color(214, 178, 128);
        }
        else
        {
            status = Words.Text("Ascension.Veterans.Status.Ready");
            statusColor = Color.Lerp(accentColor, Color.White, 0.35f);
        }

        tooltips.Insert(insertAt + 1, new TooltipLine(mod, "VeteransAltStatus", status) { OverrideColor = statusColor });
    }
}
