using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.Items.Weapons;

namespace Warhammer40kMod.Common.Players;

/// <summary>
/// Per-player combat rhythm, weapon heat, recoil, and cooldown state for the B-chapter arsenal rework.
/// Kept independent from WarhammerPlayer and FieldOrders so it adds zero cross-module coupling.
/// </summary>
public sealed class ArsenalState : ModPlayer
{
    public const float MaxChainRev = 100f;
    public const int MaxHammerSurgeCooldown = 150; // 2.5 seconds

    // Chainsword / Eviscerator engine heat & combo state
    public float ChainRev;
    public int ChainRevHold;
    public int ChainComboStep;
    public int ChainComboWindow;
    public bool ChainRipperReady;

    // Bolter recoil, climb, burst pacing, and brief muzzle flash state
    public float BolterKick;
    public float BolterClimb;
    public int BolterBurstIndex;
    public int BolterBurstTimer;
    public int MuzzleFlashTicks;
    public int MuzzleFlashMax;
    public Vector2 MuzzleFlashPos;
    public Vector2 MuzzleFlashDir;
    public bool MuzzleFlashHeavy;

    // Thunder Hammer right-click surge cooldown & leap fall-damage grace
    public int HammerSurgeCooldown;
    public int HammerSlamGrace;

    public int ChainHeatTier => ChainRev >= 75f ? 2 : ChainRev >= 35f ? 1 : 0;

    public void AddChainRev(float amount, int holdTicks = 44, float cap = MaxChainRev)
    {
        if (ChainRev < cap)
            ChainRev = Math.Min(cap, ChainRev + amount);
        ChainRevHold = Math.Max(ChainRevHold, holdTicks);
    }

    public bool ConsumeChainRev(float amount)
    {
        if (ChainRev < amount) return false;
        ChainRev = Math.Max(0f, ChainRev - amount);
        return true;
    }

    public int ConsumeComboStep(bool allowRipperFinisher, out bool ripperEmpowered)
    {
        ripperEmpowered = false;
        if (allowRipperFinisher && ChainRipperReady && ChainRev >= 60f)
        {
            ChainRipperReady = false;
            ConsumeChainRev(35f);
            ChainComboStep = 0;
            ChainComboWindow = 58;
            ripperEmpowered = true;
            return 2;
        }

        int step = ChainComboWindow > 0 ? ChainComboStep : 0;
        ChainComboStep = (step + 1) % 3;
        ChainComboWindow = 58;
        ChainRipperReady = false;
        return step;
    }

    public void RegisterBolterShot(Vector2 muzzle, Vector2 dir, bool heavy, int burstStep)
    {
        BolterKick = Math.Clamp(BolterKick * 0.45f + (heavy ? 1.0f : 0.78f), 0f, 1.15f);
        float climbAdd = heavy ? 0.14f : burstStep > 0 ? 0.09f : 0.065f;
        BolterClimb = Math.Clamp(BolterClimb + climbAdd, 0f, 0.24f);

        MuzzleFlashPos = muzzle;
        MuzzleFlashDir = dir.SafeNormalize(Vector2.UnitX * Player.direction);
        MuzzleFlashHeavy = heavy;
        MuzzleFlashMax = heavy ? 4 : 3;
        MuzzleFlashTicks = MuzzleFlashMax;
    }

    public override void ResetEffects()
    {
        if (HammerSlamGrace > 0)
            Player.noFallDmg = true;
    }

    public override void PostUpdate()
    {
        bool holdingChain = Player.HeldItem?.ModItem is Chainsword or Eviscerator;
        bool holdingBolter = Player.HeldItem?.ModItem is Bolter;
        bool holdingHammer = Player.HeldItem?.ModItem is ThunderHammer;

        // Clean state if incapacitated or dead
        if (Player.dead || !Player.active)
        {
            ResetTransientState();
            return;
        }

        // Chainsword engine decay & combo window
        if (!holdingChain || Player.CCed || Player.noItems)
        {
            ChainComboStep = 0;
            ChainComboWindow = 0;
            ChainRipperReady = false;
        }
        else if (ChainComboWindow > 0)
        {
            ChainComboWindow--;
            if (ChainComboWindow == 0)
                ChainComboStep = 0;
        }

        if (ChainRevHold > 0)
        {
            ChainRevHold--;
        }
        else if (ChainRev > 0f)
        {
            float cool = holdingChain ? 0.65f : 1.5f;
            ChainRev = Math.Max(0f, ChainRev - cool);
            if (ChainRev < 50f) ChainRipperReady = false;
        }

        // Subtle ambient heat exhaust when carrying a hot chainsword
        if (!Main.dedServ && holdingChain && ChainRev >= 40f && Main.GameUpdateCount % (ChainHeatTier == 2 ? 4 : 8) == 0)
        {
            int dustType = ChainHeatTier == 2 && Main.rand.NextBool() ? DustID.Torch : DustID.Smoke;
            Vector2 vent = Player.MountedCenter + new Vector2(Player.direction * 10f, -4f * Player.gravDir);
            Vector2 vel = new Vector2(-Player.direction * Main.rand.NextFloat(0.6f, 1.6f), -Main.rand.NextFloat(0.8f, 1.8f) * Player.gravDir);
            var d = Dust.NewDustPerfect(vent, dustType, vel, 90, default, ChainHeatTier == 2 ? 0.9f : 0.75f);
            d.noGravity = true;
            d.noLight = BattleEffects.Reduced;
        }

        // Bolter recoil & burst counter decay
        if (BolterKick > 0.001f)
            BolterKick *= 0.72f;
        else
            BolterKick = 0f;

        if (BolterClimb > 0.001f)
            BolterClimb *= 0.80f;
        else
            BolterClimb = 0f;

        if (MuzzleFlashTicks > 0)
            MuzzleFlashTicks--;

        if (BolterBurstTimer > 0)
        {
            BolterBurstTimer--;
            if (BolterBurstTimer == 0)
                BolterBurstIndex = 0;
        }
        if (!holdingBolter)
        {
            BolterBurstIndex = 0;
            BolterBurstTimer = 0;
        }

        // Thunder Hammer leap-slam cooldown & subtle ready cue
        if (HammerSurgeCooldown > 0)
        {
            HammerSurgeCooldown--;
            if (HammerSurgeCooldown == 0 && holdingHammer && Player.whoAmI == Main.myPlayer && !Main.dedServ)
            {
                BattleEffects.Play("Ready", Player.Center, 0.34f, 0.25f, 1);
                ArsenalFx.DirectionalSparks(Player.MountedCenter, -Vector2.UnitY, DustID.Electric, 5, 2.4f, 0.9f, 0.85f);
            }
        }

        if (HammerSlamGrace > 0)
            HammerSlamGrace--;
    }

    public override void UpdateDead() => ResetTransientState();
    public override void OnRespawn() => ResetTransientState();
    public override void OnEnterWorld() => ResetTransientState();

    private void ResetTransientState()
    {
        ChainRev = 0f;
        ChainRevHold = 0;
        ChainComboStep = 0;
        ChainComboWindow = 0;
        ChainRipperReady = false;
        BolterKick = 0f;
        BolterClimb = 0f;
        BolterBurstIndex = 0;
        BolterBurstTimer = 0;
        MuzzleFlashTicks = 0;
        MuzzleFlashMax = 0;
        HammerSurgeCooldown = 0;
        HammerSlamGrace = 0;
    }
}
