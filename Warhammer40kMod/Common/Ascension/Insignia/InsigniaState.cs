using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

public sealed class InsigniaVowBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoTimeDisplay[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.GetDamage(DamageClass.Melee) += 0.12f;
        player.noKnockback = true;
    }
}

public sealed class InsigniaMiasmaBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/PlasmaOverheat";

    public override void SetStaticDefaults()
    {
        Main.buffNoTimeDisplay[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.statDefense += 8;
        player.buffImmune[BuffID.Poisoned] = true;
        player.buffImmune[BuffID.Venom] = true;
    }
}

public sealed class InsigniaHexBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/ChainsawBleed";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(NPC npc, ref int buffIndex)
    {
        npc.GetGlobalNPC<InsigniaGlobalNpc>().HexedTicks = Math.Max(npc.GetGlobalNPC<InsigniaGlobalNpc>().HexedTicks, 4);
    }
}

/// <summary>
/// Per-player transient combat cadence, stack, cooldown, and held-visual state for SealWeapon00..33.
/// Zero persistent save data; cleans up on death, respawn, and world entry.
/// </summary>
public sealed class InsigniaPlayer : ModPlayer
{
    public int ActiveWeaponId = -1;
    public int ComboStep;
    public int ComboWindow;

    public int Stacks;          // Shared per-active-weapon stack (Plasma cap, Hunt Howl, Frenzy, Bastion charge, Faith, Rift)
    public int StackDecay;
    public int AltCooldown;
    public int DashCooldown;
    public int HealCooldown;

    public int DeathwatchMode;  // 0: Hellfire, 1: Kraken, 2: Vengeance, 3: Dragonfire
    public int ChaosAspect;     // 0: Blood, 1: Plague, 2: Change, 3: Excess

    public int GaleBuffTicks;       // White Scars post-rush arc boost
    public int RedThirstTicks;      // Blood Angels post-dive attack speed
    public int ShadowBuffTicks;     // Raven Guard guaranteed backstab crit
    public int VanguardBuffTicks;   // Sons of Horus post-speartip crit
    public int KataBuffTicks;       // Custodes bolter->glaive tempo surge
    public int BraceTicks;          // Iron Warriors stationary siege brace
    public int StealthTicks;        // Carcharodons brief void-mist ambush

    public int Serial;              // Monotonic FIFO serial for owned deployables

    // Visual recoil & muzzle flash
    public float Recoil;
    public int FlashTicks;
    public Vector2 FlashPos;
    public Vector2 FlashDir;
    public Color FlashAccent;

    public bool IsBraced => BraceTicks >= 36;

    public void AddStack(int amount, int max, int decayTicks = 300)
    {
        Stacks = Math.Clamp(Stacks + amount, 0, max);
        StackDecay = decayTicks;
    }

    public int ConsumeAllStacks()
    {
        int s = Stacks;
        Stacks = 0;
        StackDecay = 0;
        return s;
    }

    public int NextCombo(int cycle, int windowTicks = 54)
    {
        int step = ComboWindow > 0 ? ComboStep % cycle : 0;
        ComboStep = (step + 1) % cycle;
        ComboWindow = windowTicks;
        return step;
    }

    public void RegisterFire(Vector2 muzzle, Vector2 dir, Color accent, float recoil = 1f, int flashTicks = 5)
    {
        Recoil = Math.Clamp(recoil, 0.25f, 1.5f);
        FlashTicks = Math.Max(FlashTicks, flashTicks);
        FlashPos = muzzle;
        FlashDir = dir.SafeNormalize(Vector2.UnitX * Player.direction);
        FlashAccent = accent;
    }

    public override void ResetEffects()
    {
        if (RedThirstTicks > 0)
            Player.GetAttackSpeed(DamageClass.Melee) += 0.16f;
        if (VanguardBuffTicks > 0)
            Player.GetCritChance(DamageClass.Melee) += 15f;
        if (KataBuffTicks > 0)
            Player.GetAttackSpeed(DamageClass.Melee) += 0.18f;
        if (StealthTicks > 0)
            Player.moveSpeed += 0.24f;
    }

    public override void PostUpdate()
    {
        if (!Player.active || Player.dead)
        {
            ResetTransient();
            return;
        }

        int heldId = Player.HeldItem?.ModItem is InsigniaWeaponBase w ? w.FactionIndex : -1;
        if (heldId != ActiveWeaponId)
        {
            ActiveWeaponId = heldId;
            ComboStep = 0;
            ComboWindow = 0;
            Stacks = 0;
            StackDecay = 0;
            BraceTicks = 0;
        }

        if (ComboWindow > 0)
        {
            ComboWindow--;
            if (ComboWindow == 0) ComboStep = 0;
        }

        if (StackDecay > 0)
        {
            StackDecay--;
            if (StackDecay == 0) Stacks = 0;
        }

        if (AltCooldown > 0) AltCooldown--;
        if (DashCooldown > 0) DashCooldown--;
        if (HealCooldown > 0) HealCooldown--;
        if (GaleBuffTicks > 0) GaleBuffTicks--;
        if (RedThirstTicks > 0) RedThirstTicks--;
        if (ShadowBuffTicks > 0) ShadowBuffTicks--;
        if (VanguardBuffTicks > 0) VanguardBuffTicks--;
        if (KataBuffTicks > 0) KataBuffTicks--;
        if (StealthTicks > 0) StealthTicks--;

        // Iron Warriors Siege Entrench (brace while stationary)
        if (ActiveWeaponId == 10 && MathF.Abs(Player.velocity.X) < 0.65f && MathF.Abs(Player.velocity.Y) < 0.65f)
            BraceTicks = Math.Min(60, BraceTicks + 1);
        else
            BraceTicks = Math.Max(0, BraceTicks - 3);

        if (Recoil > 0.01f) Recoil *= 0.76f;
        else Recoil = 0f;
        if (FlashTicks > 0) FlashTicks--;
    }

    public override void UpdateDead() => ResetTransient();
    public override void OnRespawn() => ResetTransient();
    public override void OnEnterWorld() => ResetTransient();

    private void ResetTransient()
    {
        ActiveWeaponId = -1;
        ComboStep = 0;
        ComboWindow = 0;
        Stacks = 0;
        StackDecay = 0;
        AltCooldown = 0;
        DashCooldown = 0;
        HealCooldown = 0;
        GaleBuffTicks = 0;
        RedThirstTicks = 0;
        ShadowBuffTicks = 0;
        VanguardBuffTicks = 0;
        KataBuffTicks = 0;
        BraceTicks = 0;
        StealthTicks = 0;
        Recoil = 0f;
        FlashTicks = 0;
    }
}

/// <summary>
/// Lightweight per-NPC faction tactical mark state for cross-action synergies.
/// </summary>
public sealed class InsigniaGlobalNpc : GlobalNPC
{
    public override bool InstancePerEntity => true;

    public int TacticalLock;        // 06 Ultramarines (0..3)
    public int TacticalLockTicks;
    public int MagmaBrandTicks;     // 07 Salamanders
    public int SonicEchoTicks;      // 09 Emperor's Children
    public int TerrorMarkTicks;     // 11 Night Lords
    public int HexedTicks;          // 16 Word Bearers
    public int ForeseenTicks;       // 22 Blood Ravens
    public int ServoFocusTicks;     // 05 Iron Hands
    public int SynapseTagTicks;     // 30 Hive
    public int MarkerlightTicks;    // 33 Blue Suits

    public override void PostAI(NPC npc)
    {
        if (TacticalLockTicks > 0)
        {
            TacticalLockTicks--;
            if (TacticalLockTicks == 0) TacticalLock = 0;
        }
        if (MagmaBrandTicks > 0) MagmaBrandTicks--;
        if (SonicEchoTicks > 0) SonicEchoTicks--;
        if (TerrorMarkTicks > 0) TerrorMarkTicks--;
        if (HexedTicks > 0) HexedTicks--;
        if (ForeseenTicks > 0) ForeseenTicks--;
        if (ServoFocusTicks > 0) ServoFocusTicks--;
        if (SynapseTagTicks > 0) SynapseTagTicks--;
        if (MarkerlightTicks > 0) MarkerlightTicks--;
    }

    public override void UpdateLifeRegen(NPC npc, ref int damage)
    {
        if (HexedTicks > 0)
        {
            if (npc.lifeRegen > 0) npc.lifeRegen = 0;
            npc.lifeRegen -= 28;
            if (damage < 4) damage = 4;
        }
    }

    public override void ModifyHitByProjectile(NPC npc, Projectile projectile, ref NPC.HitModifiers modifiers)
    {
        if (!projectile.friendly) return;

        // Tyranid Synapse Prey summon tag works with all summon projectiles (including vanilla minions!)
        if (SynapseTagTicks > 0 && (projectile.DamageType == DamageClass.Summon || projectile.DamageType == DamageClass.SummonMeleeSpeed))
            modifiers.FlatBonusDamage += 8;

        // Iron Hands Servo Focus boosts summon projectiles slightly
        if (ServoFocusTicks > 0 && projectile.DamageType == DamageClass.Summon)
            modifiers.SourceDamage *= 1.12f;

        // Tau Markerlight boosts Blue Suit & summon precision
        if (MarkerlightTicks > 0 && projectile.DamageType == DamageClass.Summon)
        {
            modifiers.SourceDamage *= 1.14f;
            modifiers.ArmorPenetration += 10;
        }

        // Blood Ravens Foreseen boosts magic hits
        if (ForeseenTicks > 0 && projectile.DamageType == DamageClass.Magic)
            modifiers.ArmorPenetration += 12;
    }

    public override void DrawEffects(NPC npc, ref Color drawColor)
    {
        if (Main.dedServ || !npc.active) return;

        // Subtle, capped tinting / sparks for active marks (respects ReduceFlashes)
        int step = BattleEffects.Reduced ? 14 : 8;
        if (Main.GameUpdateCount % step != (uint)(npc.whoAmI % step)) return;

        if (HexedTicks > 0)
        {
            var d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.CrimsonTorch, 0f, -0.8f, 80, default, 0.9f);
            d.noGravity = true;
            d.noLight = BattleEffects.Reduced;
        }
        else if (MarkerlightTicks > 0)
        {
            var d = Dust.NewDustDirect(npc.Top - new Vector2(4f, 6f), 8, 8, DustID.GoldFlame, 0f, -0.4f, 60, default, 0.85f);
            d.noGravity = true;
            d.noLight = BattleEffects.Reduced;
        }
        else if (TerrorMarkTicks > 0)
        {
            var d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.Electric, 0f, -0.6f, 80, default, 0.8f);
            d.noGravity = true;
            d.noLight = BattleEffects.Reduced;
        }
        else if (SynapseTagTicks > 0)
        {
            var d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.CursedTorch, 0f, -0.6f, 80, default, 0.85f);
            d.noGravity = true;
            d.noLight = BattleEffects.Reduced;
        }
    }
}

/// <summary>
/// Bounded, practice-compatible NPC targeting and safe reward checks for Insignia weapons.
/// </summary>
internal static class InsigniaTarget
{
    internal static bool CanTarget(NPC npc, bool allowDummy = true)
    {
        if (npc == null || !npc.active || npc.life <= 0 || npc.friendly || npc.townNPC || npc.dontTakeDamage)
            return false;
        if (npc.type == NPCID.TargetDummy)
            return allowDummy;
        if (npc.immortal || npc.CountsAsACritter || NPCID.Sets.CountsAsCritter[npc.type])
            return false;
        if (npc.damage <= 0 && npc.lifeMax <= 5)
            return false;
        return true;
    }

    internal static bool IsRealEnemyForProcs(NPC npc)
    {
        if (npc == null || !npc.active) return false;
        if (npc.type == NPCID.TargetDummy || npc.SpawnedFromStatue || npc.lifeMax <= 5) return false;
        if (npc.friendly || npc.townNPC || npc.immortal) return false;
        if (npc.TryGetGlobalNPC<BattleOrigin>(out var origin) && origin.Trial != 0) return false;
        return true;
    }

    internal static int FindNearest(Vector2 origin, float maxRange, bool requireLoS = true, int excludeNpc = -1, Func<NPC, float> scoreBias = null)
    {
        int best = -1;
        float bestScore = maxRange * maxRange;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.whoAmI == excludeNpc || !CanTarget(npc))
                continue;
            float dSq = Vector2.DistanceSquared(origin, npc.Center);
            if (dSq >= maxRange * maxRange)
                continue;
            if (requireLoS && !Collision.CanHitLine(origin, 2, 2, npc.position, npc.width, npc.height))
                continue;
            float score = dSq;
            if (npc.type == NPCID.TargetDummy)
                score *= 1.8f; // Prefer real foes over target dummies when both are in range
            if (scoreBias != null)
                score *= scoreBias(npc);
            if (score < bestScore)
            {
                bestScore = score;
                best = npc.whoAmI;
            }
        }
        return best;
    }

    internal static Vector2 SafeMuzzle(Player player, Vector2 dir, float dist, float upOffset = 2f)
    {
        Vector2 start = player.MountedCenter;
        Vector2 target = start + dir * dist - Vector2.UnitY * (upOffset * player.gravDir);
        if (Collision.CanHitLine(start, 2, 2, target, 2, 2))
            return target;
        Vector2 closer = start + dir * MathF.Min(12f, dist * 0.4f);
        return Collision.CanHitLine(start, 2, 2, closer, 2, 2) ? closer : start;
    }

    internal static bool TrySafeBlinkPoint(Player player, Vector2 desired, float maxDist, out Vector2 landing)
    {
        Vector2 start = player.Center;
        Vector2 delta = desired - start;
        float len = delta.Length();
        if (!float.IsFinite(len) || len < 16f)
        {
            landing = start;
            return false;
        }
        Vector2 dir = delta / len;
        float clamped = MathF.Min(len, maxDist);

        // Walk backward from target to find a clean, in-bounds, non-solid, non-lava landing box for the player
        for (float d = clamped; d >= 36f; d -= 16f)
        {
            Vector2 candCenter = start + dir * d;
            Vector2 topLeft = candCenter - new Vector2(player.width * 0.5f, player.height * 0.5f);
            if (!WorldGen.InWorld((int)(topLeft.X / 16f), (int)(topLeft.Y / 16f), 10) ||
                !WorldGen.InWorld((int)((topLeft.X + player.width) / 16f), (int)((topLeft.Y + player.height) / 16f), 10))
                continue;
            if (!player.lavaImmune && Collision.LavaCollision(topLeft, player.width, player.height))
                continue;
            if (!Collision.SolidCollision(topLeft, player.width, player.height))
            {
                landing = topLeft;
                return true;
            }
        }
        landing = start;
        return false;
    }

    internal static void SyncedStrike(NPC npc, int damage, int hitDir, float knockBack, DamageClass damageType)
    {
        if (npc == null || !npc.active || npc.dontTakeDamage || npc.immortal) return;
        var hit = npc.CalculateHitInfo(Math.Max(1, damage), hitDir, false, knockBack, damageType, true);
        npc.StrikeNPC(hit);
        if (Main.netMode != NetmodeID.SinglePlayer)
            NetMessage.SendStrikeNPC(npc, hit);
    }

    internal static int EnforceOwnedCap(Player player, int projType, int factionKey, int maxKeep)
    {
        int count = 0;
        Projectile oldest = null;
        float oldestSerial = float.MaxValue;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != player.whoAmI || p.type != projType) continue;
            if ((int)p.ai[0] != factionKey) continue;
            count++;
            if (p.localAI[0] < oldestSerial)
            {
                oldestSerial = p.localAI[0];
                oldest = p;
            }
        }
        if (count >= maxKeep && oldest != null)
        {
            oldest.Kill();
            count--;
        }
        return count;
    }
}
