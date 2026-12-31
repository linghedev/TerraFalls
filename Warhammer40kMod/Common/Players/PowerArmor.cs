using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Counterplay;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Buffs;
using Warhammer40kMod.Content.Items.Armor;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Common.Players;

internal enum PowerSuit : byte { None, Astartes, Terminator }

public enum SuitDiveStage : byte { None, Telegraph, Descending, Recovery }

public sealed class JumpJets : ExtraJump
{
    public override Position GetDefaultPosition() => new Before(SandstormInABottle);
    public override float GetDurationMultiplier(Player player) => 1.25f;

    public override bool CanStart(Player player)
    {
        var armor = player.GetModPlayer<PowerArmor>();
        if (armor.IsDiving || armor.IsDashing)
            return false;
        if (!PowerArmor.ClassicMode && armor.WantsDiveTrigger(player))
            return false;
        if (player.GetModPlayer<CounterplayPlayer>() is { IsEvading: true } or { IsParryActive: true })
            return false;
        return true;
    }

    public override void OnStarted(Player player, ref bool playSound)
    {
        playSound = false;
        var armor = player.GetModPlayer<PowerArmor>();
        armor.OnJumpJetStarted();

        BattleEffects.Play("Boost", player.Center, 0.72f, 0.04f);
        if (!Main.dedServ)
        {
            Vector2 foot = player.gravDir > 0 ? player.Bottom : player.Top;
            BattleEffects.Sparks(foot, DustID.Torch, 10, 3.2f, 1.25f, Vector2.UnitY * 4.2f * player.gravDir);
            BattleEffects.Sparks(foot, DustID.IceTorch, 6, 2.2f, 1.1f, Vector2.UnitY * 3.5f * player.gravDir);
            BattleEffects.Kick(player.Center, 2.2f);
        }
    }

    public override void UpdateHorizontalSpeeds(Player player)
    {
        player.maxRunSpeed *= 1.58f;
        player.runAcceleration *= 2.15f;
    }

    public override void ShowVisuals(Player player)
    {
        if (Main.dedServ)
            return;
        var armor = player.GetModPlayer<PowerArmor>();
        armor.NoteJumpJetVisualTick();

        if (PowerArmor.ClassicMode)
        {
            Vector2 pack = player.Center - Vector2.UnitX * player.direction * 13f;
            Vector2 thrust = new(-player.direction * 1.4f, 6f * player.gravDir);
            BattleEffects.Sparks(pack, DustID.IceTorch, 3, 0.95f, 1.4f, thrust);
            BattleEffects.Sparks(pack + thrust * 2f, DustID.Torch, 2, 1.2f, 1.1f, thrust);
            Lighting.AddLight(pack, 0.35f, 0.47f, 0.74f);
            return;
        }

        Vector2 nozzle = armor.GetThrusterNozzleWorld();
        Vector2 exhaust = new(-player.direction * 1.8f - player.velocity.X * 0.25f, 6.4f * player.gravDir);
        if (Main.GameUpdateCount % 2 == 0)
        {
            BattleEffects.Sparks(nozzle, DustID.IceTorch, 2, 0.9f, 1.15f, exhaust);
            BattleEffects.Sparks(nozzle + exhaust * 1.4f, DustID.Torch, 2, 1.15f, 1.05f, exhaust);
        }
        Lighting.AddLight(nozzle, 0.38f, 0.56f, 0.88f);
    }
}

public sealed class PowerArmor : ModPlayer
{
    // --- Rollback toggle ---
    // Set to true to revert to 1.0.0 classic visuals and pure double-jump behavior.
    public static bool ClassicMode;

    // --- Tuning constants ---
    public const float MaxThrusterFuel = 100f;
    internal const int AstartesDonDuration = 56;
    internal const int TerminatorDonDuration = 64;

    internal const int AstartesDashDuration = 14;
    internal const int TerminatorDashDuration = 12;
    internal const int AstartesDashCooldown = 68;
    internal const int TerminatorDashCooldown = 105;
    internal const float AstartesDashCost = 45f;
    internal const float TerminatorDashCost = 55f;

    internal const int DiveTelegraphTicks = 6;
    internal const int DiveMaxDescendingTicks = 56;
    internal const int AstartesDiveCooldown = 120;
    internal const int TerminatorDiveCooldown = 150;
    internal const float AstartesDiveCost = 50f;
    internal const float TerminatorDiveCost = 65f;
    internal const int IronHaloMaxCooldown = 900;

    private const int TapWindowTicks = 14;
    private const int UnequipResetTicks = 120;

    // --- Active suit state ---
    internal PowerSuit Suit;
    internal PowerSuit EquippedHeadSuit;
    internal PowerSuit EquippedBodySuit;
    internal PowerSuit EquippedLegsSuit;

    // --- Public HUD-readable state API ---
    public bool WearingPowerArmor => Suit != PowerSuit.None;
    public bool IsAstartes => Suit == PowerSuit.Astartes;
    public bool IsTerminator => Suit == PowerSuit.Terminator;

    public float ThrusterFuel { get; private set; } = MaxThrusterFuel;
    public float ThrusterFuelRatio => MathHelper.Clamp(ThrusterFuel / MaxThrusterFuel, 0f, 1f);

    public int DashCooldown { get; private set; }
    public int DashCooldownMax => IsTerminator ? TerminatorDashCooldown : AstartesDashCooldown;
    public float DashCooldownRatio => DashCooldownMax > 0 ? MathHelper.Clamp(DashCooldown / (float)DashCooldownMax, 0f, 1f) : 0f;

    public int DiveCooldown { get; private set; }
    public int DiveCooldownMax => IsTerminator ? TerminatorDiveCooldown : AstartesDiveCooldown;
    public float DiveCooldownRatio => DiveCooldownMax > 0 ? MathHelper.Clamp(DiveCooldown / (float)DiveCooldownMax, 0f, 1f) : 0f;

    public float DashFuelCost => IsTerminator ? TerminatorDashCost : AstartesDashCost;
    public float DiveFuelCost => IsTerminator ? TerminatorDiveCost : AstartesDiveCost;

    public bool CanDashNow => !ClassicMode && CanUseThrusterAbilities && DashCooldown == 0 && !IsDashing && !IsDiving && ThrusterFuel >= DashFuelCost;
    public bool CanDiveNow => !ClassicMode && CanUseThrusterAbilities && DiveCooldown == 0 && !IsDashing && !IsDiving && ThrusterFuel >= DiveFuelCost;
    public bool ThrusterLockedOut => !WearingPowerArmor || !CanUseThrusterAbilities;

    public bool IsDonning => DonningTimer > 0 && DonningDuration > 0;
    public float DonningProgress => IsDonning ? MathHelper.Clamp(DonningTimer / (float)DonningDuration, 0f, 1f) : 0f;
    public bool IsDashing => DashTimer > 0;
    public bool IsDiving => DiveStage != SuitDiveStage.None;
    public bool IsJumpJetActive => IsAstartes && (Player.GetJumpState<JumpJets>().Active || _jumpJetVisualGrace > 0);
    public bool IsThrusterActive => IsDashing || DiveStage is SuitDiveStage.Telegraph or SuitDiveStage.Descending || IsJumpJetActive;

    public bool IronHaloReady => ShieldReady;
    public int IronHaloCooldownTicks { get; private set; }
    public float IronHaloChargeRatio => !IsTerminator ? 0f :
        IronHaloReady ? 1f : MathHelper.Clamp(1f - IronHaloCooldownTicks / (float)IronHaloMaxCooldown, 0f, 1f);

    // --- Internal animation & visual telemetry (read by SuitLayer) ---
    internal bool ShieldReady => Suit == PowerSuit.Terminator && !Player.HasBuff<IronHalo>();
    internal int DonningTimer;
    internal int DonningDuration;
    internal PowerSuit DonningSuit;
    internal int DashTimer;
    internal int DashDuration;
    internal Vector2 DashDirection = Vector2.UnitX;
    internal SuitDiveStage DiveStage;
    internal int DiveTicks;
    internal float DiveStartY;
    internal float PackPitch;
    internal float PackThrust;
    internal float VisorFlare;
    internal int VentTimer;
    internal int SlamImpactFlash;
    internal Vector2[] DashAfterPos = new Vector2[5];
    internal float[] DashAfterAlpha = new float[5];

    // --- Private runtime trackers ---
    private PowerSuit _donnedSuit;
    private int _unequippedTicks;
    private int _donCooldown;
    private int _worldGrace = 35;
    private int _lastPieceCount;
    private int _pieceLatchCooldown;

    private int _tapDir;
    private int _tapWindow;
    private int _airTicks;
    private int _fuelDelay;
    private int _jumpJetVisualGrace;
    private bool _dashHitGraceUsed;
    private bool _skipNormalLandingThud;

    // Self-tracked rising-edge input state captured in PostUpdateEquips (after all ModPlayer.SetControls
    // and before vanilla DashMovement/JumpMovement clear releaseLeft/releaseRight/releaseJump).
    private bool _prevControlLeft = true;
    private bool _prevControlRight = true;
    private bool _prevControlJump = true;
    private bool _pressedLeftThisTick;
    private bool _pressedRightThisTick;
    private bool _pressedJumpThisTick;
    private bool _groundedAtStartOfTick;

    private float _fall;
    private float _distance;
    private bool _wasReady;

    // --- Cached equip slots for zero-allocation draw checks ---
    internal static int AstartesHeadSlot = -1, AstartesBodySlot = -1, AstartesLegsSlot = -1;
    internal static int TerminatorHeadSlot = -1, TerminatorBodySlot = -1, TerminatorLegsSlot = -1;

    internal static void EnsureSlotsCached()
    {
        if (AstartesHeadSlot >= 0) return;
        AstartesHeadSlot = EquipLoader.GetEquipSlot(ModContent.GetInstance<Warhammer40kMod>(), nameof(AstartesHelmet), EquipType.Head);
        AstartesBodySlot = EquipLoader.GetEquipSlot(ModContent.GetInstance<Warhammer40kMod>(), nameof(AstartesBreastplate), EquipType.Body);
        AstartesLegsSlot = EquipLoader.GetEquipSlot(ModContent.GetInstance<Warhammer40kMod>(), nameof(AstartesGreaves), EquipType.Legs);
        TerminatorHeadSlot = EquipLoader.GetEquipSlot(ModContent.GetInstance<Warhammer40kMod>(), nameof(TerminatorHelmet), EquipType.Head);
        TerminatorBodySlot = EquipLoader.GetEquipSlot(ModContent.GetInstance<Warhammer40kMod>(), nameof(TerminatorBreastplate), EquipType.Body);
        TerminatorLegsSlot = EquipLoader.GetEquipSlot(ModContent.GetInstance<Warhammer40kMod>(), nameof(TerminatorGreaves), EquipType.Legs);
    }

    internal bool HasVisiblePowerHead => Player.head == AstartesHeadSlot || Player.head == TerminatorHeadSlot;
    internal bool HasVisiblePowerBody => Player.body == AstartesBodySlot || Player.body == TerminatorBodySlot;
    internal bool HasVisiblePowerLegs => Player.legs == AstartesLegsSlot || Player.legs == TerminatorLegsSlot;

    internal bool CanUseThrusterAbilities
    {
        get
        {
            if (Suit == PowerSuit.None || Player.dead || Player.ghost)
                return false;
            if (Player.mount.Active)
                return false;
            if (Player.GetModPlayer<WalkerPilot>().Model != Order.None)
                return false;
            if (Player.CCed || Player.stoned || Player.webbed || Player.frozen || Player.tongued || Player.shimmering)
                return false;
            if (Player.pulley || Player.grappling[0] >= 0 || Player.sleeping.isSleeping || Player.sitting.isSitting)
                return false;
            return true;
        }
    }

    private static bool InputBlocked =>
        Main.dedServ || !Main.hasFocus || Main.gameMenu || Main.drawingPlayerChat ||
        Main.editSign || Main.editChest || Main.ingameOptionsWindow ||
        PlayerInput.WritingText || Main.blockInput || Main.mapFullscreen;

    private bool HasGroundSupport(bool acceptPlatforms)
    {
        int leftTile = Math.Clamp((int)((Player.position.X + 2f) / 16f), 0, Main.maxTilesX - 1);
        int rightTile = Math.Clamp((int)((Player.position.X + Player.width - 2f) / 16f), 0, Main.maxTilesX - 1);

        if (Player.gravDir > 0f)
        {
            float footY = Player.Bottom.Y;
            int rowInside = Math.Clamp((int)((footY - 1f) / 16f), 0, Main.maxTilesY - 1);
            int rowBelow = Math.Clamp((int)((footY + 2f) / 16f), 0, Main.maxTilesY - 1);

            for (int tx = leftTile; tx <= rightTile; tx++)
            {
                if (IsFloorTileSupporting(tx, rowBelow, footY, acceptPlatforms))
                    return true;
                if (rowInside != rowBelow && IsFloorTileSupporting(tx, rowInside, footY, acceptPlatforms))
                    return true;
            }
            return false;
        }
        else
        {
            float headY = Player.Top.Y;
            int rowInside = Math.Clamp((int)((headY + 1f) / 16f), 0, Main.maxTilesY - 1);
            int rowAbove = Math.Clamp((int)((headY - 2f) / 16f), 0, Main.maxTilesY - 1);

            for (int tx = leftTile; tx <= rightTile; tx++)
            {
                if (IsCeilingTileSupporting(tx, rowAbove, headY))
                    return true;
                if (rowInside != rowAbove && IsCeilingTileSupporting(tx, rowInside, headY))
                    return true;
            }
            return false;
        }
    }

    private static bool IsFloorTileSupporting(int tx, int ty, float footY, bool acceptPlatforms)
    {
        Tile t = Main.tile[tx, ty];
        if (!t.HasUnactuatedTile)
            return false;

        int type = t.TileType;
        bool isPlatform = Main.tileSolidTop[type];
        bool isSolid = Main.tileSolid[type] && !isPlatform;
        if (!isSolid && !(acceptPlatforms && isPlatform))
            return false;

        float tileTop = ty * 16f;
        float tileBottom = tileTop + 16f;

        if (t.IsHalfBlock)
        {
            float halfTop = tileTop + 8f;
            return footY >= halfTop - 3f && footY <= halfTop + 4f;
        }

        if (t.Slope is SlopeType.SlopeDownLeft or SlopeType.SlopeDownRight)
            return footY >= tileTop - 3f && footY <= tileBottom + 2f;

        return footY >= tileTop - 3f && footY <= tileTop + 4f;
    }

    private static bool IsCeilingTileSupporting(int tx, int ty, float headY)
    {
        Tile t = Main.tile[tx, ty];
        if (!t.HasUnactuatedTile)
            return false;

        int type = t.TileType;
        if (!Main.tileSolid[type] || Main.tileSolidTop[type])
            return false;

        float tileTop = ty * 16f;
        float tileBottom = tileTop + 16f;

        if (t.Slope is SlopeType.SlopeUpLeft or SlopeType.SlopeUpRight)
            return headY >= tileTop - 2f && headY <= tileBottom + 3f;

        return headY >= tileBottom - 4f && headY <= tileBottom + 3f;
    }

    // Valid at PostUpdateEquips (pre-gravity) and PostUpdate (post-collision).
    // Rejects rising jumps and genuine falls while handling flat tiles, platforms, half-blocks, and slopes.
    private bool IsGrounded()
    {
        float vy = Player.velocity.Y * Player.gravDir;
        float maxStandingVy = Math.Clamp(Player.gravity, 0.05f, 0.8f) + 0.05f;
        if (vy < -0.05f || vy > maxStandingVy)
            return false;
        return HasGroundSupport(acceptPlatforms: true);
    }

    internal bool WantsDiveTrigger(Player player)
    {
        if (ClassicMode || player.whoAmI != Main.myPlayer || InputBlocked)
            return false;
        if (!CanUseThrusterAbilities || player.gravDir != 1f)
            return false;
        if (player.wet && !player.merman)
            return false;
        if (DiveCooldown > 0 || ThrusterFuel < DiveFuelCost || IsDiving || IsDashing)
            return false;
        if (player.GetModPlayer<CounterplayPlayer>() is { IsEvading: true } or { IsParryActive: true })
            return false;
        if (_airTicks < 4 || _groundedAtStartOfTick)
            return false;
        return player.controlDown && _pressedJumpThisTick;
    }

    internal Vector2 GetThrusterNozzleWorld()
    {
        float xOff = -Player.direction * (IsTerminator ? 10f : 12f);
        float yOff = (IsTerminator ? -2f : 1f) * Player.gravDir;
        return Player.Center + new Vector2(xOff, yOff);
    }

    internal void OnJumpJetStarted()
    {
        _jumpJetVisualGrace = 10;
        PackThrust = Math.Max(PackThrust, 1f);
        VisorFlare = Math.Max(VisorFlare, 0.45f);
    }

    internal void NoteJumpJetVisualTick()
    {
        _jumpJetVisualGrace = 4;
        PackThrust = Math.Max(PackThrust, 0.92f);
    }

    internal void GrantDashContactGrace()
    {
        if (_dashHitGraceUsed || !IsDashing)
            return;
        _dashHitGraceUsed = true;
        if (Player.immuneTime < 14)
        {
            Player.immune = true;
            Player.SetImmuneTimeForAllTypes(14);
        }
    }

    public override void Unload()
    {
        AstartesHeadSlot = AstartesBodySlot = AstartesLegsSlot = -1;
        TerminatorHeadSlot = TerminatorBodySlot = TerminatorLegsSlot = -1;
        ClassicMode = false;
    }

    public override void ResetEffects()
    {
        Suit = PowerSuit.None;
        EquippedHeadSuit = PowerSuit.None;
        EquippedBodySuit = PowerSuit.None;
        EquippedLegsSuit = PowerSuit.None;
        _pressedLeftThisTick = false;
        _pressedRightThisTick = false;
        _pressedJumpThisTick = false;
    }

    public override void OnEnterWorld()
    {
        EnsureSlotsCached();
        ResetTransientStates(fullFuel: true);
        _worldGrace = 35;
        _donnedSuit = DetectCurrentSetFromArmorSlots();
        _lastPieceCount = CountPowerArmorPieces();
        _unequippedTicks = 0;
        _donCooldown = 0;
    }

    public override void OnRespawn()
    {
        ResetTransientStates(fullFuel: true);
        _worldGrace = 20;
        _donnedSuit = DetectCurrentSetFromArmorSlots();
        _lastPieceCount = CountPowerArmorPieces();
        _unequippedTicks = 0;
    }

    public override void UpdateDead()
    {
        ResetTransientStates(fullFuel: false);
        _wasReady = false;
        _fall = _distance = 0f;
    }

    private void ResetTransientStates(bool fullFuel)
    {
        DonningTimer = 0;
        DonningDuration = 0;
        DonningSuit = PowerSuit.None;
        DashTimer = 0;
        DashDuration = 0;
        DiveStage = SuitDiveStage.None;
        DiveTicks = 0;
        DashCooldown = 0;
        DiveCooldown = 0;
        _tapDir = 0;
        _tapWindow = 0;
        _airTicks = 0;
        _fuelDelay = 0;
        _jumpJetVisualGrace = 0;
        _dashHitGraceUsed = false;
        _skipNormalLandingThud = false;
        _prevControlLeft = true;
        _prevControlRight = true;
        _prevControlJump = true;
        _pressedLeftThisTick = false;
        _pressedRightThisTick = false;
        _pressedJumpThisTick = false;
        _groundedAtStartOfTick = false;
        PackPitch = 0f;
        PackThrust = 0f;
        VisorFlare = 0f;
        VentTimer = 0;
        SlamImpactFlash = 0;
        Array.Clear(DashAfterAlpha);
        if (fullFuel)
            ThrusterFuel = MaxThrusterFuel;
    }

    private PowerSuit DetectCurrentSetFromArmorSlots()
    {
        int faction = Ascension.Conquest.Suit(Player);
        if (faction >= 0) return Ascension.RegaliaCatalog.IsHeavySuit(faction) ? PowerSuit.Terminator : PowerSuit.Astartes;
        Item head = Player.armor[0];
        Item body = Player.armor[1];
        Item legs = Player.armor[2];
        if (head.type == ModContent.ItemType<AstartesHelmet>() &&
            body.type == ModContent.ItemType<AstartesBreastplate>() &&
            legs.type == ModContent.ItemType<AstartesGreaves>())
            return PowerSuit.Astartes;
        if (head.type == ModContent.ItemType<TerminatorHelmet>() &&
            body.type == ModContent.ItemType<TerminatorBreastplate>() &&
            legs.type == ModContent.ItemType<TerminatorGreaves>())
            return PowerSuit.Terminator;
        return PowerSuit.None;
    }

    private int CountPowerArmorPieces()
    {
        int count = 0;
        for (int i = 0; i < 3; i++)
        {
            int t = Player.armor[i].type;
            if (Ascension.Conquest.Piece(t)>=0 || t == ModContent.ItemType<AstartesHelmet>() ||
                t == ModContent.ItemType<AstartesBreastplate>() ||
                t == ModContent.ItemType<AstartesGreaves>() ||
                t == ModContent.ItemType<TerminatorHelmet>() ||
                t == ModContent.ItemType<TerminatorBreastplate>() ||
                t == ModContent.ItemType<TerminatorGreaves>())
                count++;
        }
        return count;
    }

    public override bool ConsumableDodge(Player.HurtInfo info)
    {
        if (!ShieldReady || info.PvP || info.Damage < 1) return false;
        Player.AddBuff(ModContent.BuffType<IronHalo>(), IronHaloMaxCooldown);
        Player.immune = true;
        Player.SetImmuneTimeForAllTypes(48);
        VisorFlare = Math.Max(VisorFlare, 1f);
        return true;
    }

    public override void PostUpdateEquips()
    {
        EnsureSlotsCached();

        // Track Iron Halo remaining ticks for HUD telemetry.
        int haloIdx = Player.FindBuffIndex(ModContent.BuffType<IronHalo>());
        IronHaloCooldownTicks = haloIdx >= 0 ? Player.buffTime[haloIdx] : 0;

        // While actively dashing or diving, grant crisp movement authority and fall protection.
        if (IsDashing || DiveStage is SuitDiveStage.Telegraph or SuitDiveStage.Descending)
        {
            Player.noFallDmg = true;
            Player.noKnockback = true;
            if (DiveStage == SuitDiveStage.Descending)
                Player.maxFallSpeed = Math.Max(Player.maxFallSpeed, IsTerminator ? 24f : 21f);
        }

        // Evaluate grounded state and airborne counter BEFORE JumpMovement() and gravity integration,
        // so JumpJets.CanStart() and PreUpdateMovement() observe the exact same ground & edge state.
        if (Player.dead || Player.ghost)
        {
            _groundedAtStartOfTick = false;
            _airTicks = 0;
        }
        else
        {
            _groundedAtStartOfTick = IsGrounded();
            if (_groundedAtStartOfTick)
                _airTicks = 0;
            else if (_airTicks < 600)
                _airTicks++;
        }

        // Capture direction/jump rising edges AFTER all ModPlayer.SetControls() hooks have run
        // and BEFORE vanilla DashMovement()/JumpMovement() clear releaseLeft/releaseRight/releaseJump.
        if (Player.whoAmI == Main.myPlayer && !Main.dedServ)
        {
            if (InputBlocked || Player.dead || Player.ghost)
            {
                _pressedLeftThisTick = false;
                _pressedRightThisTick = false;
                _pressedJumpThisTick = false;
                _prevControlLeft = true;
                _prevControlRight = true;
                _prevControlJump = true;
                _tapDir = 0;
                _tapWindow = 0;
            }
            else
            {
                bool left = Player.controlLeft;
                bool right = Player.controlRight;
                bool jump = Player.controlJump;
                _pressedLeftThisTick = left && !_prevControlLeft;
                _pressedRightThisTick = right && !_prevControlRight;
                _pressedJumpThisTick = jump && !_prevControlJump;
                _prevControlLeft = left;
                _prevControlRight = right;
                _prevControlJump = jump;
            }
        }
    }

    public override void PreUpdateMovement()
    {
        if (Player.dead || Player.ghost)
            return;

        // Grounded state for dash pitch: true when standing at start of tick and not launching upward.
        bool grounded = _groundedAtStartOfTick && Player.velocity.Y * Player.gravDir >= -0.05f;

        // Cancel active maneuvers immediately if suit removed or locked out (mount/UFO/Walker/CC).
        if (!CanUseThrusterAbilities || ClassicMode)
        {
            if (IsDashing || IsDiving)
                CancelManeuvers(broadcast: Player.whoAmI == Main.myPlayer);
            _tapDir = 0;
            _tapWindow = 0;
            return;
        }

        // Local player input detection (uses ONLY existing Jump + Direction keys).
        if (Player.whoAmI == Main.myPlayer)
        {
            if (!InputBlocked)
            {
                CheckDiveInput();
                CheckDirectionalDashInput(grounded);
            }
            else
            {
                _tapDir = 0;
                _tapWindow = 0;
            }
        }

        // Drive active dash physics.
        if (IsDashing)
            UpdateDashMovement();

        // Drive active dive-slam physics.
        if (IsDiving)
            UpdateDiveMovement();
    }

    private void CheckDiveInput()
    {
        if (!WantsDiveTrigger(Player))
            return;

        StartDive(fromNetwork: false);
    }

    private void CheckDirectionalDashInput(bool grounded)
    {
        if (Player.GetModPlayer<CounterplayPlayer>() is { IsEvading: true } or { IsParryActive: true })
        {
            _tapDir = 0;
            _tapWindow = 0;
            return;
        }

        if (_tapWindow > 0)
            _tapWindow--;
        else
            _tapDir = 0;

        bool freshLeft = _pressedLeftThisTick && !Player.controlRight;
        bool freshRight = _pressedRightThisTick && !Player.controlLeft;

        int tapped = freshLeft ? -1 : freshRight ? 1 : 0;
        if (tapped == 0)
            return;

        if (tapped == _tapDir && _tapWindow > 0)
        {
            _tapDir = 0;
            _tapWindow = 0;

            if (DashCooldown > 0 || IsDashing || IsDiving || ThrusterFuel < DashFuelCost)
                return;

            float dy = 0f;
            if (IsAstartes)
            {
                if (Player.controlUp && !Player.controlDown)
                    dy = -0.58f;
                else if (Player.controlDown && !Player.controlUp && !grounded)
                    dy = 0.42f;
            }
            else if (IsTerminator)
            {
                if (Player.controlUp && !Player.controlDown && !grounded)
                    dy = -0.24f;
            }

            Vector2 dir = Vector2.Normalize(new Vector2(tapped, dy));
            StartDash(dir, fromNetwork: false);
        }
        else
        {
            _tapDir = tapped;
            _tapWindow = TapWindowTicks;
        }
    }

    internal void StartDash(Vector2 direction, bool fromNetwork)
    {
        if (Suit == PowerSuit.None || Player.dead || Player.ghost || Player.mount.Active || Player.GetModPlayer<WalkerPilot>().Model != Order.None)
            return;

        direction = direction.SafeNormalize(Vector2.UnitX * Player.direction);
        DashDirection = direction;
        DashDuration = IsTerminator ? TerminatorDashDuration : AstartesDashDuration;
        DashTimer = DashDuration;
        _dashHitGraceUsed = false;

        if (!fromNetwork)
        {
            ThrusterFuel = Math.Max(0f, ThrusterFuel - DashFuelCost);
            _fuelDelay = 24;
            DashCooldown = DashCooldownMax;
        }

        // Suppress vanilla dash accessories on the same double-tap so they don't stack awkwardly.
        Player.dashDelay = Math.Max(Player.dashDelay, DashDuration + 12);
        Player.direction = direction.X >= 0f ? 1 : -1;
        Player.fallStart = (int)(Player.position.Y / 16f);

        float launchSpeed = IsTerminator ? 13.8f : 15.8f;
        if (Player.wet && !Player.ignoreWater)
            launchSpeed *= 0.78f;
        Player.velocity = direction * launchSpeed;

        PackThrust = 1.25f;
        VisorFlare = Math.Max(VisorFlare, 0.85f);
        VentTimer = Math.Max(VentTimer, 12);

        if (!Main.dedServ)
        {
            // Seed initial afterimage at launch origin so frame 1 already shows crisp dash trail.
            for (int i = DashAfterPos.Length - 1; i > 0; i--)
            {
                DashAfterPos[i] = DashAfterPos[i - 1];
                DashAfterAlpha[i] = DashAfterAlpha[i - 1] * 0.72f;
            }
            DashAfterPos[0] = Player.position;
            DashAfterAlpha[0] = 0.68f;

            BattleEffects.Play("Boost", Player.Center, IsTerminator ? 0.82f : 0.72f, IsTerminator ? -0.22f : 0.14f);
            BattleEffects.Play("Rush", Player.Center, 0.56f, IsTerminator ? -0.18f : 0.08f, 2);
            BattleEffects.Kick(Player.Center, IsTerminator ? 4.2f : 2.8f);
            Vector2 nozzle = GetThrusterNozzleWorld();
            int sparkDust = IsTerminator ? DustID.Electric : DustID.Torch;
            BattleEffects.Sparks(nozzle, sparkDust, 12, 3.6f, 1.35f, -direction * 5.5f);
            BattleEffects.Sparks(nozzle, DustID.IceTorch, 6, 2.2f, 1.1f, -direction * 4f);
        }

        // Spawn combat ram/wake projectile on owning peer only (vanilla syncs projectile in MP).
        // Send ArmorNetOp.Dash BEFORE spawning so the server learns dash state ahead of SyncProjectile.
        if (!fromNetwork && Player.whoAmI == Main.myPlayer)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                FieldOrders.SendArmorDash(Suit, direction);

            int baseDmg = IsTerminator ? 92 : 42;
            int scaledDmg = Math.Max(1, (int)Player.GetTotalDamage(DamageClass.Melee).ApplyTo(baseDmg));
            float kb = IsTerminator ? 9.5f : 6.0f;
            Projectile.NewProjectile(
                Player.GetSource_FromThis("wh40k_thruster"),
                Player.Center,
                direction * launchSpeed,
                ModContent.ProjectileType<ThrusterDashWake>(),
                scaledDmg,
                kb,
                Player.whoAmI,
                IsTerminator ? 1f : 0f,
                DashDuration);
        }
    }

    internal void StartDive(bool fromNetwork)
    {
        if (Suit == PowerSuit.None || Player.dead || Player.ghost || Player.mount.Active || Player.GetModPlayer<WalkerPilot>().Model != Order.None)
            return;

        DiveStage = SuitDiveStage.Telegraph;
        DiveTicks = 0;
        DiveStartY = Player.Bottom.Y;
        DashTimer = 0;

        if (!fromNetwork)
        {
            ThrusterFuel = Math.Max(0f, ThrusterFuel - DiveFuelCost);
            _fuelDelay = 30;
            DiveCooldown = DiveCooldownMax;
        }

        Player.fallStart = (int)(Player.position.Y / 16f);
        // Brief apex invert telegraph: arrest upward drift smoothly before snapping down.
        Player.velocity = new Vector2(Player.velocity.X * 0.45f, Math.Min(Player.velocity.Y * 0.2f, -1.8f));

        PackThrust = 1.15f;
        VisorFlare = Math.Max(VisorFlare, 0.95f);

        if (!Main.dedServ)
        {
            BattleEffects.Play("Lock", Player.Center, 0.62f, IsTerminator ? -0.2f : 0.12f);
            BattleEffects.Play("Boost", Player.Center, 0.58f, IsTerminator ? -0.28f : -0.04f, 2);
            BattleEffects.Sparks(Player.Top, IsTerminator ? DustID.Electric : DustID.IceTorch, 9, 2.8f, 1.2f, -Vector2.UnitY * 3f);
        }

        if (!fromNetwork && Player.whoAmI == Main.myPlayer && Main.netMode == NetmodeID.MultiplayerClient)
            FieldOrders.SendArmorDiveStart(Suit);
    }

    private void UpdateDashMovement()
    {
        DashTimer--;
        float progress = 1f - DashTimer / (float)Math.Max(1, DashDuration);
        float speed = IsTerminator ? 13.8f : 15.8f;
        if (Player.wet && !Player.ignoreWater)
            speed *= 0.78f;

        if (progress < 0.72f)
        {
            Player.velocity = DashDirection * speed;
            Player.gravity = 0f;
            if (Math.Abs(DashDirection.X) > 0.1f)
                Player.direction = DashDirection.X >= 0f ? 1 : -1;
        }
        else
        {
            // Smooth exit blend so momentum feels athletic, not brick-walled.
            float damp = IsTerminator ? 0.84f : 0.89f;
            Player.velocity.X *= damp;
            if (DashDirection.Y < 0f)
                Player.velocity.Y *= 0.86f;
        }

        Player.fallStart = (int)(Player.position.Y / 16f);
        PackThrust = Math.Max(PackThrust, 1.15f);

        // Shift afterimage ring buffer (2px-snapped positions drawn by SuitLayer).
        if (!Main.dedServ && DashTimer % 2 == 0)
        {
            for (int i = DashAfterPos.Length - 1; i > 0; i--)
            {
                DashAfterPos[i] = DashAfterPos[i - 1];
                DashAfterAlpha[i] = DashAfterAlpha[i - 1] * 0.72f;
            }
            DashAfterPos[0] = Player.position;
            DashAfterAlpha[0] = 0.72f;

            Vector2 nozzle = GetThrusterNozzleWorld();
            BattleEffects.Sparks(nozzle, IsTerminator ? DustID.Electric : DustID.Torch, 2, 1.4f, 1.15f, -DashDirection * 3.8f);
            Lighting.AddLight(nozzle, IsTerminator ? new Vector3(0.32f, 0.74f, 0.96f) : new Vector3(0.92f, 0.56f, 0.24f));
        }
    }

    private void UpdateDiveMovement()
    {
        DiveTicks++;
        Player.fallStart = (int)(Player.position.Y / 16f);

        if (DiveStage == SuitDiveStage.Telegraph)
        {
            Player.gravity = 0f;
            Player.velocity.X *= 0.85f;
            Player.velocity.Y = MathHelper.Lerp(Player.velocity.Y, -0.6f, 0.35f);
            PackThrust = 1.1f;

            if (DiveTicks >= DiveTelegraphTicks)
            {
                DiveStage = SuitDiveStage.Descending;
                DiveTicks = 0;
                DiveStartY = Player.Bottom.Y;
                float diveSpeed = IsTerminator ? 22.5f : 19.5f;
                Player.velocity.Y = diveSpeed;
                if (!Main.dedServ)
                {
                    BattleEffects.Play("Rush", Player.Center, 0.75f, IsTerminator ? -0.3f : -0.1f);
                    BattleEffects.Kick(Player.Center, IsTerminator ? 3.2f : 2f);
                }
            }
            return;
        }

        if (DiveStage == SuitDiveStage.Descending)
        {
            float targetY = IsTerminator ? 23f : 20f;
            Player.velocity.Y = Math.Max(Player.velocity.Y, targetY);

            // Allow controlled horizontal steering toward target during dive.
            if (Player.whoAmI == Main.myPlayer && !InputBlocked)
            {
                float steer = (Player.controlRight ? 1f : 0f) - (Player.controlLeft ? 1f : 0f);
                float maxSteer = IsTerminator ? 4.2f : 6.0f;
                if (steer != 0f)
                {
                    Player.velocity.X = MathHelper.Clamp(Player.velocity.X + steer * 0.55f, -maxSteer, maxSteer);
                    Player.direction = steer > 0f ? 1 : -1;
                }
                else
                {
                    Player.velocity.X *= 0.92f;
                }
            }

            PackThrust = 1.35f;

            if (!Main.dedServ)
            {
                Vector2 nozzle = Player.Top + new Vector2(-Player.direction * 4f, 4f);
                BattleEffects.Sparks(nozzle, IsTerminator ? DustID.Electric : DustID.Torch, 2, 1.6f, 1.25f, -Vector2.UnitY * 5f);
                Lighting.AddLight(Player.Center, IsTerminator ? new Vector3(0.34f, 0.78f, 1f) : new Vector3(0.95f, 0.58f, 0.25f));
            }
            return;
        }

        if (DiveStage == SuitDiveStage.Recovery)
        {
            Player.velocity.X *= 0.78f;
            if (DiveTicks >= (IsTerminator ? 10 : 8))
            {
                DiveStage = SuitDiveStage.None;
                DiveTicks = 0;
            }
        }
    }

    internal void TriggerDiveSlamImpact(float fallRatio, bool fromNetwork)
    {
        if (Suit == PowerSuit.None || Player.dead || Player.ghost || Player.mount.Active || Player.GetModPlayer<WalkerPilot>().Model != Order.None)
            return;
        if (fromNetwork && SlamImpactFlash > 8)
            return;

        fallRatio = MathHelper.Clamp(fallRatio, 0f, 1f);
        DiveStage = SuitDiveStage.Recovery;
        DiveTicks = 0;
        _skipNormalLandingThud = true;
        SlamImpactFlash = 14;
        VentTimer = Math.Max(VentTimer, 22);
        VisorFlare = 1f;
        Player.velocity.X *= 0.35f;

        Vector2 ground = Player.Bottom;

        if (!Main.dedServ)
        {
            BattleEffects.Play("Landing", ground, IsTerminator ? 0.95f : 0.84f, IsTerminator ? -0.18f : 0.04f);
            if (IsTerminator)
                BattleEffects.Play("Hammer", ground, 0.78f, -0.12f, 2);
            BattleEffects.Kick(ground, (IsTerminator ? 7.2f : 4.8f) * (0.75f + 0.35f * fallRatio), 920f);
            BattleEffects.Sparks(ground, DustID.Smoke, IsTerminator ? 16 : 12, 4.4f, 1.45f, -Vector2.UnitY * 2.5f);
            BattleEffects.Sparks(ground, IsTerminator ? DustID.Electric : DustID.Torch, IsTerminator ? 16 : 12, 5.2f, 1.35f, -Vector2.UnitY * 3.4f);
            BattleEffects.Burst(ground - Vector2.UnitY * 6f, IsTerminator ? Color.Cyan : Color.Gold, IsTerminator ? 20 : 14, IsTerminator ? 7.5f : 5.8f);
        }

        if (!fromNetwork && Player.whoAmI == Main.myPlayer)
        {
            // Brief impact grace so slamming directly onto an enemy doesn't immediately face-tank contact damage.
            if (Player.immuneTime < 16)
            {
                Player.immune = true;
                Player.SetImmuneTimeForAllTypes(16);
            }

            float baseDmg = IsTerminator
                ? MathHelper.Lerp(125f, 195f, fallRatio)
                : MathHelper.Lerp(58f, 102f, fallRatio);
            int scaledDmg = Math.Max(1, (int)Player.GetTotalDamage(DamageClass.Melee).ApplyTo(baseDmg));
            float kb = IsTerminator ? 10.5f : 7.5f;

            // Main radial landing blast.
            Projectile.NewProjectile(
                Player.GetSource_FromThis("wh40k_thruster"),
                ground - Vector2.UnitY * 10f,
                Vector2.Zero,
                ModContent.ProjectileType<ThrusterSlamWave>(),
                scaledDmg,
                kb,
                Player.whoAmI,
                IsTerminator ? 1f : 0f,
                fallRatio);

            // Paired ground-hugging shock ripples.
            int rippleDmg = Math.Max(1, (int)(scaledDmg * (IsTerminator ? 0.68f : 0.56f)));
            float rippleSpeed = IsTerminator ? 9.5f : 8.2f;
            for (int dir = -1; dir <= 1; dir += 2)
            {
                Projectile.NewProjectile(
                    Player.GetSource_FromThis("wh40k_thruster"),
                    ground - Vector2.UnitY * 10f,
                    new Vector2(dir * rippleSpeed, 0f),
                    ModContent.ProjectileType<ThrusterGroundRipple>(),
                    rippleDmg,
                    kb * 0.72f,
                    Player.whoAmI,
                    IsTerminator ? 1f : 0f,
                    fallRatio);
            }

            if (Main.netMode == NetmodeID.MultiplayerClient)
                FieldOrders.SendArmorDiveLand(Suit, fallRatio);
        }
    }

    internal void CancelManeuvers(bool broadcast)
    {
        bool hadActive = IsDashing || IsDiving;
        DashTimer = 0;
        DiveStage = SuitDiveStage.None;
        DiveTicks = 0;
        if (hadActive && broadcast && Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
            FieldOrders.SendArmorCancel();
    }

    internal void StartDonningSequence(PowerSuit suit, bool fromNetwork)
    {
        if (suit == PowerSuit.None || ClassicMode || Player.dead || Player.ghost || Player.mount.Active ||
            Player.GetModPlayer<WalkerPilot>().Model != Order.None)
            return;

        DonningSuit = suit;
        DonningDuration = suit == PowerSuit.Terminator ? TerminatorDonDuration : AstartesDonDuration;
        DonningTimer = 1;
        _donnedSuit = suit;
        _unequippedTicks = 0;
        _donCooldown = suit == PowerSuit.Terminator ? 90 : 75;
        VisorFlare = 0f;

        if (!Main.dedServ)
        {
            BattleEffects.Play("Servo", Player.Center, 0.52f, suit == PowerSuit.Terminator ? -0.24f : -0.05f, 2);
            BattleEffects.Sparks(Player.Bottom - Vector2.UnitY * 8f, DustID.Smoke, 5, 1.8f, 1.0f, -Vector2.UnitY * 1.2f);
        }

        if (!fromNetwork && Player.whoAmI == Main.myPlayer && Main.netMode == NetmodeID.MultiplayerClient)
            FieldOrders.SendArmorDonning(suit);
    }

    public override void PostUpdate()
    {
        if (_worldGrace > 0) _worldGrace--;
        if (_donCooldown > 0) _donCooldown--;
        if (_pieceLatchCooldown > 0) _pieceLatchCooldown--;
        if (DashCooldown > 0) DashCooldown--;
        if (DiveCooldown > 0) DiveCooldown--;
        if (_jumpJetVisualGrace > 0) _jumpJetVisualGrace--;
        if (VentTimer > 0) VentTimer--;
        if (SlamImpactFlash > 0) SlamImpactFlash--;
        if (VisorFlare > 0f) VisorFlare = Math.Max(0f, VisorFlare - 0.04f);

        // Decay dash afterimages smoothly.
        for (int i = 0; i < DashAfterAlpha.Length; i++)
            if (DashAfterAlpha[i] > 0f)
                DashAfterAlpha[i] = Math.Max(0f, DashAfterAlpha[i] - 0.085f);

        // Check Dive-Slam landing or safety abort after tile collision has resolved.
        if (DiveStage == SuitDiveStage.Descending)
        {
            bool hitGround = Player.velocity.Y == 0f ||
                (DiveTicks >= 2 && HasGroundSupport(acceptPlatforms: !Player.controlDown));

            if (hitGround)
            {
                float dropDistance = Math.Max(0f, Player.Bottom.Y - DiveStartY);
                float fallRatio = MathHelper.Clamp(dropDistance / 288f, 0f, 1f);
                TriggerDiveSlamImpact(fallRatio, fromNetwork: Player.whoAmI != Main.myPlayer);
            }
            else if ((Player.wet && !Player.merman && DiveTicks >= 6) || DiveTicks >= DiveMaxDescendingTicks)
            {
                // Clean abort on deep liquid entry or bottomless fall cap.
                DiveStage = SuitDiveStage.None;
                DiveTicks = 0;
                VentTimer = Math.Max(VentTimer, 14);
                if (!Main.dedServ && Player.wet)
                {
                    BattleEffects.Sparks(Player.Center, DustID.Cloud, 10, 3.2f, 1.3f, -Vector2.UnitY * 2.2f);
                    BattleEffects.Play("Wave", Player.Center, 0.36f, 0.45f, 2);
                }
                if (Player.whoAmI == Main.myPlayer && Main.netMode == NetmodeID.MultiplayerClient)
                    FieldOrders.SendArmorCancel();
            }
        }

        // Handle donning sequence detection & anti-spam hysteresis.
        UpdateDonningState();

        // Recharge thruster fuel cleanly when not actively burning.
        UpdateThrusterFuel();

        // Smooth jump-pack mechanical pitch & glow for rendering.
        UpdatePackKinematics();

        if (Suit == PowerSuit.None || Player.dead)
        {
            _wasReady = false;
            _fall = _distance = 0f;
            _skipNormalLandingThud = false;
            return;
        }

        if (Main.dedServ)
            return;

        UpdateClientLightingAndAudio();
    }

    private int CountEquippedPieces()
    {
        int count = 0;
        if (EquippedHeadSuit != PowerSuit.None) count++;
        if (EquippedBodySuit != PowerSuit.None) count++;
        if (EquippedLegsSuit != PowerSuit.None) count++;
        return count;
    }

    private void UpdateDonningState()
    {
        if (Player.dead || Player.ghost)
        {
            DonningTimer = 0;
            return;
        }

        int pieces = CountEquippedPieces();
        if (_worldGrace > 0)
        {
            // Silently record what the player already entered/respawned with.
            if (Suit != PowerSuit.None)
                _donnedSuit = Suit;
            _lastPieceCount = pieces;
            return;
        }

        // Subtle single-piece metallic latch feedback when equipping piece 1 or 2 (non-intrusive).
        if (!ClassicMode && pieces > _lastPieceCount && pieces < 3 && _pieceLatchCooldown == 0 &&
            Player.GetModPlayer<WalkerPilot>().Model == Order.None)
        {
            _pieceLatchCooldown = 18;
            if (!Main.dedServ)
            {
                BattleEffects.Play("Servo", Player.Center, 0.34f, 0.16f, 2);
                BattleEffects.Sparks(Player.Center, DustID.Torch, 3, 1.8f, 0.85f);
            }
        }
        _lastPieceCount = pieces;

        if (Suit == PowerSuit.None)
        {
            DonningTimer = 0;
            if (_donnedSuit != PowerSuit.None)
            {
                _unequippedTicks++;
                if (_unequippedTicks >= UnequipResetTicks)
                {
                    _donnedSuit = PowerSuit.None;
                    _unequippedTicks = 0;
                }
            }
            return;
        }

        _unequippedTicks = 0;

        // Trigger full donning ceremony only on genuine new suit equip or tier change.
        if (!ClassicMode &&
            Player.whoAmI == Main.myPlayer &&
            Suit != _donnedSuit &&
            _donCooldown == 0 &&
            Player.GetModPlayer<WalkerPilot>().Model == Order.None &&
            !Player.mount.Active)
        {
            StartDonningSequence(Suit, fromNetwork: false);
        }

        if (DonningTimer <= 0)
            return;

        // Cancel cleanly if entering a Walker mid-donning.
        if (Player.GetModPlayer<WalkerPilot>().Model != Order.None)
        {
            DonningTimer = 0;
            return;
        }

        DonningTimer++;
        bool heavy = DonningSuit == PowerSuit.Terminator;
        int t = DonningTimer;

        if (!Main.dedServ)
        {
            // Stage 1a: Greaves lock
            if (t == 10)
            {
                BattleEffects.Play("Step", Player.Bottom, 0.56f, heavy ? -0.18f : 0.12f, 2);
                BattleEffects.Sparks(Player.Bottom - Vector2.UnitY * 8f, DustID.Torch, 5, 2.2f, 0.95f);
                BattleEffects.Kick(Player.Bottom, heavy ? 1.8f : 1.1f);
            }
            // Stage 1b: Breastplate & pauldrons clamp lock
            else if (t == 17)
            {
                BattleEffects.Play("Lock", Player.Center, 0.54f, heavy ? -0.22f : 0.02f, 2);
                BattleEffects.Sparks(Player.Center + new Vector2(Player.direction * 4f, -2f), heavy ? DustID.Electric : DustID.GoldFlame, 6, 2.4f, 1.0f);
                BattleEffects.Kick(Player.Center, heavy ? 2.1f : 1.3f);
            }
            // Stage 2a: Jump pack / dorsal manifold lock
            else if (t == 24)
            {
                BattleEffects.Play("Servo", Player.Center, 0.52f, heavy ? -0.26f : -0.06f, 2);
                BattleEffects.Sparks(GetThrusterNozzleWorld(), DustID.Smoke, 5, 1.8f, 1.05f, new Vector2(-Player.direction * 1.8f, 1.2f));
            }
            // Stage 2b: Helmet airtight seal
            else if (t == 28)
            {
                BattleEffects.Play("Lock", Player.Top + Vector2.UnitY * 10f, 0.68f, heavy ? -0.14f : 0.14f, 2);
                BattleEffects.Sparks(Player.Top + new Vector2(Player.direction * 4f, 14f), heavy ? DustID.Electric : DustID.GoldFlame, 7, 2.2f, 1.0f);
                BattleEffects.Kick(Player.Center, heavy ? 2.4f : 1.5f);
            }
            // Stage 3: Visor ignition & optical sweep
            else if (t == 31)
            {
                VisorFlare = 1.0f;
                BattleEffects.Play("Ready", Player.Top + Vector2.UnitY * 10f, 0.54f, heavy ? -0.12f : 0.12f, 2);
            }
            // Stage 4: Cryo-vent depressurization
            else if (t == 35)
            {
                VentTimer = Math.Max(VentTimer, heavy ? 26 : 20);
                BattleEffects.Play("Wave", Player.Center, 0.34f, heavy ? 0.22f : 0.42f, 2);
                if (heavy)
                    BattleEffects.Burst(Player.Center, Color.LightSkyBlue, 14, 4.4f);
            }

            // Sparse cool cryo-mist puffs during stage 4 (respecting ReduceFlashes).
            if (t >= 35 && t <= (heavy ? 54 : 49) && t % (BattleEffects.Reduced ? 4 : 2) == 0)
            {
                Vector2 ventPos = GetThrusterNozzleWorld() + new Vector2(0f, -4f * Player.gravDir);
                Vector2 ventVel = new(-Player.direction * Main.rand.NextFloat(1.6f, 3.1f), Main.rand.NextFloat(-1.4f, 1.1f));
                var mist = Dust.NewDustPerfect(ventPos, DustID.Cloud, ventVel, 110,
                    heavy ? new Color(180, 240, 255) : new Color(205, 228, 250), Main.rand.NextFloat(0.85f, 1.25f));
                mist.noGravity = true;
                mist.noLight = BattleEffects.Reduced;
            }
        }

        if (DonningTimer >= DonningDuration)
        {
            DonningTimer = 0;
            DonningDuration = 0;
        }
    }

    private void UpdateThrusterFuel()
    {
        if (Suit == PowerSuit.None || Player.dead)
        {
            ThrusterFuel = MaxThrusterFuel;
            return;
        }

        if (_fuelDelay > 0)
        {
            _fuelDelay--;
            return;
        }

        if (IsDashing || DiveStage is SuitDiveStage.Telegraph or SuitDiveStage.Descending)
            return;

        bool grounded = IsGrounded();
        float rate = IsTerminator
            ? (grounded ? 0.78f : 0.32f)
            : (grounded ? 1.05f : 0.45f);

        if (ThrusterFuel < MaxThrusterFuel)
            ThrusterFuel = Math.Min(MaxThrusterFuel, ThrusterFuel + rate);
    }

    private void UpdatePackKinematics()
    {
        if (Main.dedServ)
            return;

        float targetPitch = 0f;
        float targetThrust = 0f;

        if (IsDashing)
        {
            targetPitch = Player.direction * -0.45f + DashDirection.Y * Player.direction * 0.35f;
            targetThrust = 1.2f;
        }
        else if (DiveStage == SuitDiveStage.Telegraph)
        {
            targetPitch = Player.direction * 0.55f;
            targetThrust = 1.1f;
        }
        else if (DiveStage == SuitDiveStage.Descending)
        {
            targetPitch = Player.direction * 0.72f;
            targetThrust = 1.35f;
        }
        else if (IsJumpJetActive)
        {
            targetPitch = -MathHelper.Clamp(Player.velocity.X * 0.035f, -0.32f, 0.32f);
            targetThrust = 0.95f;
        }
        else if (!IsGrounded() && Player.velocity.Y < -2f && Suit == PowerSuit.Astartes)
        {
            // Subtle climb tilt on normal jump.
            targetPitch = Player.direction * -0.14f;
            targetThrust = 0.16f;
        }
        else
        {
            // Slight forward athletic lean while sprinting.
            targetPitch = MathHelper.Clamp(Player.velocity.X * 0.024f, -0.18f, 0.18f);
            targetThrust = 0f;
        }

        PackPitch = MathHelper.Lerp(PackPitch, targetPitch, 0.28f);
        PackThrust = MathHelper.Lerp(PackThrust, targetThrust, targetThrust > PackThrust ? 0.45f : 0.18f);
    }

    private void UpdateClientLightingAndAudio()
    {
        if (!Player.invis)
        {
            // Visor lamp dims during early donning before visor ignition at tick 31.
            float lampScale = 1f;
            if (IsDonning)
                lampScale = DonningTimer < 30 ? 0f : MathHelper.Clamp((DonningTimer - 29) / 10f, 0f, 1.25f);
            else if (VisorFlare > 0f)
                lampScale = 1f + VisorFlare * 0.35f * BattleEffects.Flash;

            if (lampScale > 0.01f)
            {
                Vector2 lamp = Player.Center + new Vector2(Player.direction * 8f, -7f * Player.gravDir);
                Vector3 color = Suit == PowerSuit.Terminator
                    ? new Vector3(0.46f, 0.62f, 0.68f)
                    : new Vector3(0.44f, 0.42f, 0.56f);
                Lighting.AddLight(lamp, color * lampScale);
            }
        }

        // Terminator Iron Halo ready/break audio & subtle ambient orbit (preserved from 1.0.0).
        bool ready = ShieldReady;
        if (ready)
        {
            Lighting.AddLight(Player.Center, 0.08f, 0.18f, 0.29f);
            if (!_wasReady)
            {
                BattleEffects.Play("Ready", Player.Center, 0.47f);
                BattleEffects.Burst(Player.Center, Color.LightSkyBlue);
            }
            if (Main.GameUpdateCount % (BattleEffects.Reduced ? 6 : 3) == 0)
            {
                Vector2 s = (Main.GameUpdateCount * 0.095f).ToRotationVector2() * new Vector2(21f, 29f);
                var dust = Dust.NewDustPerfect(Player.Center + s, DustID.IceTorch, Vector2.Zero, 80, default, 0.9f);
                dust.noGravity = true;
                dust.noLight = BattleEffects.Reduced;
            }
        }
        else if (_wasReady && Suit == PowerSuit.Terminator)
        {
            BattleEffects.Play("Shield", Player.Center);
            BattleEffects.Burst(Player.Center, Color.LightBlue, 28, 8);
            BattleEffects.Kick(Player.Center, 4);
        }
        _wasReady = ready;

        if (Player.mount.Active)
        {
            _fall = 0f;
            _skipNormalLandingThud = false;
            return;
        }

        bool heavy = Suit == PowerSuit.Terminator;
        Vector2 ground = Player.gravDir > 0 ? Player.Bottom : Player.Top;
        if (Player.velocity.Y == 0f)
        {
            if (_fall > 6f && !_skipNormalLandingThud)
            {
                BattleEffects.Play("Step", ground, 0.68f, heavy ? -0.35f : -0.22f);
                BattleEffects.Sparks(ground, DustID.Smoke, 10, 3f, 1.2f, -Vector2.UnitY * 2f * Player.gravDir);
                BattleEffects.Kick(ground, heavy ? 5f : 2.4f);
                _distance = 0f;
            }
            _skipNormalLandingThud = false;

            if (!IsDashing)
            {
                _distance += Math.Min(10f, Math.Abs(Player.velocity.X));
                if (_distance >= 48f)
                {
                    _distance -= 48f;
                    BattleEffects.Play("Step", ground, heavy ? 0.34f : 0.22f, heavy ? -0.15f : 0.08f, 2);
                }
            }
        }
        _fall = Player.velocity.Y * Player.gravDir;
    }

    public override void HideDrawLayers(PlayerDrawSet drawInfo)
    {
        if (ClassicMode || drawInfo.headOnlyRender || drawInfo.shadow != 0f || !IsDonning)
            return;
        if (Player.GetModPlayer<WalkerPilot>().Model != Order.None)
            return;

        EnsureSlotsCached();

        // Hide real vanilla greaves during ticks 1..9 while SuitDonningLayer clamps them in.
        if (DonningTimer <= 9 && HasVisiblePowerLegs)
            PlayerDrawLayers.Leggings.Hide();

        // Hide real vanilla helmet during ticks 1..27 while SuitDonningLayer shows undersuit cowl & lowers helmet cleanly.
        if (DonningTimer <= 27 && HasVisiblePowerHead)
            PlayerDrawLayers.Head.Hide();
    }
}
