using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

internal static class OrdnanceUtil
{
    internal const float MaxOrbitalRange = 980f;
    internal const float MaxDeployRange = 540f;

    internal static bool CanAutoTarget(NPC npc)
    {
        if (npc == null || !npc.active || npc.life <= 0)
            return false;
        if (npc.friendly || npc.townNPC || npc.immortal || npc.dontTakeDamage)
            return false;
        if (npc.CountsAsACritter || NPCID.Sets.CountsAsCritter[npc.type])
            return false;
        return npc.CanBeChasedBy();
    }

    internal static int FindNearestHostile(Vector2 origin, float maxRange, bool requireLineOfSight = true, int excludeNpc = -1)
    {
        int best = -1;
        float bestDistSq = maxRange * maxRange;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.whoAmI == excludeNpc || !CanAutoTarget(npc))
                continue;
            float distSq = Vector2.DistanceSquared(origin, npc.Center);
            if (distSq >= bestDistSq)
                continue;
            if (requireLineOfSight && !Collision.CanHitLine(origin, 2, 2, npc.position, npc.width, npc.height))
                continue;
            bestDistSq = distSq;
            best = npc.whoAmI;
        }
        return best;
    }

    internal static Vector2 ClampAim(Player player, Vector2 rawCursor, float maxRange)
    {
        if (!float.IsFinite(rawCursor.X) || !float.IsFinite(rawCursor.Y))
            return player.Center + Vector2.UnitX * (player.direction * 220f);
        Vector2 delta = rawCursor - player.Center;
        float lenSq = delta.LengthSquared();
        if (!float.IsFinite(lenSq) || lenSq < 4f)
            return player.Center + Vector2.UnitX * (player.direction * 180f);
        if (lenSq > maxRange * maxRange)
            return player.Center + Vector2.Normalize(delta) * maxRange;
        return rawCursor;
    }

    /// <summary>
    /// Bounded tile scan (max 34 tile checks) to find a safe ground surface below/near the target
    /// for orbital pads, mortar lanes, and deployed sentries. Never modifies any tile.
    /// </summary>
    internal static Vector2 SnapToGround(Vector2 desired, int maxDownTiles = 26, int maxUpTiles = 8)
    {
        int tx = (int)(desired.X / 16f);
        int ty = (int)(desired.Y / 16f);
        if (!WorldGen.InWorld(tx, ty, 6))
            return desired;

        // If cursor is inside solid blocks, step upward slightly to find open airspace above floor.
        if (IsSupportTile(tx, ty))
        {
            for (int up = 1; up <= maxUpTiles; up++)
            {
                int cy = ty - up;
                if (!WorldGen.InWorld(tx, cy, 6)) break;
                if (!IsSupportTile(tx, cy))
                    return new Vector2(desired.X, (cy + 1) * 16f);
            }
            return desired;
        }

        // Scan downward to find the first solid surface or platform below cursor.
        for (int down = 1; down <= maxDownTiles; down++)
        {
            int cy = ty + down;
            if (!WorldGen.InWorld(tx, cy, 6)) break;
            if (IsSupportTile(tx, cy))
                return new Vector2(desired.X, cy * 16f);
        }

        return desired;
    }

    internal static bool IsSupportTile(int tx, int ty)
    {
        if (!WorldGen.InWorld(tx, ty, 4))
            return false;
        Tile tile = Framing.GetTileSafely(tx, ty);
        if (!tile.HasUnactuatedTile)
            return false;
        return Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType];
    }

    internal static Vector2 SafeMuzzle(Player player, Vector2 dir, float forwardDist, float verticalOffset = -4f)
    {
        Vector2 origin = player.MountedCenter;
        Vector2 target = origin + dir * forwardDist + new Vector2(0f, verticalOffset * player.gravDir);
        if (Collision.CanHitLine(origin, 2, 2, target, 2, 2))
            return target;
        return origin + dir * MathF.Min(12f, forwardDist);
    }

    internal static void ApplyPhysicalRecoil(Player player, Vector2 fireDir, float strength)
    {
        if (player == null || !player.active || strength <= 0f)
            return;
        float resist = player.noKnockback ? 0.45f : 1f;
        Vector2 push = -fireDir.SafeNormalize(Vector2.UnitX * player.direction) * (strength * resist);
        player.velocity.X = MathHelper.Clamp(player.velocity.X + push.X, -11.5f, 11.5f);
        player.velocity.Y = MathHelper.Clamp(player.velocity.Y + push.Y * 0.55f, -10.5f, 12f);
    }

    internal static void EjectHeavyBrass(Player player, Vector2 muzzle, Vector2 dir, bool oversized = false)
    {
        if (Main.dedServ) return;
        Vector2 breech = muzzle - dir * 16f - Vector2.UnitY * (4f * player.gravDir);
        Vector2 vel = new(
            -player.direction * Main.rand.NextFloat(1.9f, oversized ? 4.2f : 3.4f),
            Main.rand.NextFloat(oversized ? -6.2f : -5.1f, -3.2f) * player.gravDir
        );
        Dust d = Dust.NewDustPerfect(breech, ModContent.DustType<Brass>(), vel);
        d.customData = oversized ? 1 : 0;
        if (oversized) d.scale = 1.25f;
    }

    internal static void EmitStaggeredDebris(Vector2 at, int count, float speedMin, float speedMax, Color body, Color ember, float upBias = -4.6f)
    {
        if (Main.dedServ) return;
        int capped = BattleEffects.Reduced ? Math.Clamp(count / 2, 2, 12) : Math.Clamp(count, 2, 24);
        EngineEffects.SpawnDebris(at, capped, speedMin, speedMax, body, ember, upBias);
    }

    internal static LocalizedText CondText(string suffix) =>
        Language.GetText(Words.Root + "Ascension.Ordnance." + suffix);

    internal static void AddVictoryCondition(Recipe recipe, string keySuffix, Func<bool> check)
    {
        recipe.AddCondition(CondText(keySuffix), check);
    }

    internal static bool AnyFinalAvatarWon() =>
        Conquest.Won(8) || Conquest.Won(9) || Conquest.Won(10) || Conquest.Won(11);
}

/// <summary>
/// Transient per-player recoil, muzzle flash, thermal gauge, and orbital cadence state for SealWeapon82..93.
/// Never writes persistent player data; resets cleanly on death, respawn, and world entry.
/// </summary>
public sealed class OrdnancePlayer : ModPlayer
{
    // Held-weapon visual recoil & muzzle flash
    public int LastWeaponIndex;
    public float WeaponKick;
    public int FlashTicks;
    public int FlashMaxTicks;
    public Vector2 FlashPos;
    public Vector2 FlashDir;
    public Color FlashOuter;
    public Color FlashCore;
    public float FlashScale;

    // SealWeapon83 (Autocannon) spin-up & armored brace
    public float AutocannonSpin;
    public int AutocannonSpinDecay;
    public int AutocannonCounter;
    public int BraceCooldown;

    // SealWeapon85 (Twin Lascannon) focus cooldown
    public int LascannonFocusCooldown;

    // SealWeapon87 (Tarantula Sentry) serial & fire-control order cooldown
    public int SentrySerial;
    public int SentryOrderCooldown;

    // SealWeapon88 (Rail-Coil) snap vent cooldown
    public int RailVentCooldown;

    // SealWeapon89 (Graviton Imploder) serial & collapse cooldown
    public int GravSerial;
    public int GravCollapseCooldown;

    // SealWeapon90 (Sunfury Plasma Siege) dedicated safe heat gauge (0..100) & vent lock
    public float SiegeHeat;
    public int SiegeOverheatTicks;
    public int SiegeVentCooldown;

    // SealWeapon91..93 orbital & superweapon cadence timers
    public int BarrageCooldown;
    public int LanceCooldown;
    public int SuperweaponCooldown;

    // Active charge ratio for held-weapon diegetic bar (0..1)
    public float ActiveChargeRatio;
    public int ActiveChargeStage;
    public int ActiveChargeKind; // 85, 88, 90

    public void RegisterShot(
        int weaponIndex, Vector2 muzzle, Vector2 dir,
        float kick, Color outer, Color core, float flashScale = 1f, int flashDuration = 6)
    {
        LastWeaponIndex = weaponIndex;
        WeaponKick = MathF.Min(1.35f, MathF.Max(WeaponKick, kick));
        FlashPos = muzzle;
        FlashDir = dir.SafeNormalize(Vector2.UnitX * Player.direction);
        FlashOuter = outer;
        FlashCore = core;
        FlashScale = flashScale;
        FlashTicks = flashDuration;
        FlashMaxTicks = Math.Max(1, flashDuration);
    }

    public void AddSiegeHeat(float amount)
    {
        SiegeHeat = MathHelper.Clamp(SiegeHeat + amount, 0f, 100f);
        if (SiegeHeat >= 100f && SiegeOverheatTicks <= 0)
        {
            // Safe thermal lockout (never insta-kills player); forces brief cooling or RMB thermal vent.
            SiegeOverheatTicks = 90;
            BattleEffects.Play("Overload", Player.Center, 0.65f, -0.18f, 2);
            if (!Main.dedServ)
            {
                EngineEffects.SpawnSmoke(Player.MountedCenter - Vector2.UnitY * 8f, 5, 12f, 1.8f,
                    new Color(44, 54, 72), new Color(110, 224, 255), 8f, 26);
            }
        }
    }

    public override void ResetEffects()
    {
        if (ActiveChargeKind != 0)
        {
            ActiveChargeRatio = 0f;
            ActiveChargeStage = 0;
            ActiveChargeKind = 0;
        }
    }

    public override void PostUpdate()
    {
        if (!Player.active || Player.dead)
        {
            ResetTransient();
            return;
        }

        if (WeaponKick > 0.01f) WeaponKick *= 0.76f;
        else WeaponKick = 0f;
        if (FlashTicks > 0) FlashTicks--;

        if (AutocannonSpinDecay > 0)
            AutocannonSpinDecay--;
        else if (AutocannonSpin > 0f)
            AutocannonSpin = MathF.Max(0f, AutocannonSpin - 0.03f);

        if (BraceCooldown > 0) BraceCooldown--;
        if (LascannonFocusCooldown > 0) LascannonFocusCooldown--;
        if (SentryOrderCooldown > 0) SentryOrderCooldown--;
        if (RailVentCooldown > 0) RailVentCooldown--;
        if (GravCollapseCooldown > 0) GravCollapseCooldown--;
        if (SiegeVentCooldown > 0) SiegeVentCooldown--;
        if (BarrageCooldown > 0) BarrageCooldown--;
        if (LanceCooldown > 0) LanceCooldown--;
        if (SuperweaponCooldown > 0) SuperweaponCooldown--;

        if (SiegeOverheatTicks > 0)
        {
            SiegeOverheatTicks--;
            SiegeHeat = MathF.Max(0f, SiegeHeat - 0.75f);
            if (!Main.dedServ && SiegeOverheatTicks % (BattleEffects.Reduced ? 10 : 5) == 0)
            {
                ArsenalFx.DirectionalSparks(Player.MountedCenter - Vector2.UnitY * 6f, -Vector2.UnitY,
                    DustID.Electric, 1, 2.2f, 0.7f, 0.85f);
            }
        }
        else if (SiegeHeat > 0f)
        {
            float coolRate = Player.HasBuff<OrdnanceVentedBuff>() ? 0.55f : 0.28f;
            SiegeHeat = MathF.Max(0f, SiegeHeat - coolRate);
        }
    }

    public override void UpdateDead() => ResetTransient();
    public override void OnRespawn() => ResetTransient();
    public override void OnEnterWorld() => ResetTransient();

    private void ResetTransient()
    {
        WeaponKick = 0f;
        FlashTicks = 0;
        AutocannonSpin = 0f;
        AutocannonSpinDecay = 0;
        AutocannonCounter = 0;
        BraceCooldown = 0;
        LascannonFocusCooldown = 0;
        SentryOrderCooldown = 0;
        RailVentCooldown = 0;
        GravCollapseCooldown = 0;
        SiegeHeat = 0f;
        SiegeOverheatTicks = 0;
        SiegeVentCooldown = 0;
        BarrageCooldown = 0;
        LanceCooldown = 0;
        SuperweaponCooldown = 0;
        ActiveChargeRatio = 0f;
        ActiveChargeStage = 0;
        ActiveChargeKind = 0;
    }
}

/// <summary>
/// SealWeapon83 armored firing brace: anchors stance, boosts knockback resistance and defense briefly.
/// </summary>
public sealed class OrdnanceBraceBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.noKnockback = true;
        player.statDefense += 10;
        player.endurance += 0.08f;
        player.moveSpeed *= 0.84f;
        player.GetDamage(DamageClass.Ranged) += 0.10f;
    }
}

/// <summary>
/// SealWeapon90 thermal vent surge: accelerated recharge & magic heavy damage after venting siege heat.
/// </summary>
public sealed class OrdnanceVentedBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/PlasmaOverheat";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.GetDamage(DamageClass.Magic) += 0.14f;
        player.moveSpeed += 0.14f;
        player.manaRegenBonus += 18;
    }
}

/// <summary>
/// SealWeapon89 graviton crush debuff applied to non-friendly hostiles: slows movement and lowers defense.
/// </summary>
public sealed class OrdnanceGravCrushBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/ChainsawBleed";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = false;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(NPC npc, ref int buffIndex)
    {
        if (!npc.boss)
            npc.velocity *= 0.90f;
        npc.GetGlobalNPC<OrdnanceNpcDebuff>().GravCrushed = true;
    }
}

public sealed class OrdnanceNpcDebuff : GlobalNPC
{
    public override bool InstancePerEntity => true;
    public bool GravCrushed;

    public override void ResetEffects(NPC npc)
    {
        GravCrushed = false;
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (GravCrushed)
        {
            modifiers.ArmorPenetration += 14;
        }
    }

    public override void DrawEffects(NPC npc, ref Color drawColor)
    {
        if (!GravCrushed || Main.dedServ) return;
        drawColor = Color.Lerp(drawColor, new Color(172, 134, 245), 0.25f);
        if (Main.rand.NextBool(BattleEffects.Reduced ? 12 : 6))
        {
            Dust d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.PurpleTorch, 0f, 1.2f, 80, default, 0.95f);
            d.noGravity = true;
            d.noLight = BattleEffects.Reduced;
        }
    }
}
