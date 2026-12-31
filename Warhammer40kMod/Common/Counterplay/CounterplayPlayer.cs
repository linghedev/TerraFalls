using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Common.Counterplay;

public enum CounterplayParryStage : byte
{
    None = 0,
    Active = 1,
    WhiffRecovery = 2
}

/// <summary>
/// Power Armor Counterplay ModPlayer for Astartes and Terminator armor sets:
/// 1) Active Precision Parry (X): short guard window with real whiff recovery cost;
///    executes in FreeDodge (before Terminator's Iron Halo ConsumableDodge) so successful
///    parries preserve Iron Halo, while missed/idle hits still allow Iron Halo normally.
/// 2) Post-Parry Melee Riposte: single-strike guaranteed-crit high-AP melee counter window
///    consumed atomically via vanilla ModifyHitNPC/OnHitNPC callbacks (no duplicate damage).
/// 3) 8-Way Short Vector Evade (Z): velocity + Collision.TileCollision driven micro-step
///    in all 8 directions that cannot clip through walls, doors, or terrain.
/// </summary>
public sealed class CounterplayPlayer : ModPlayer
{
    // --- Feature toggle (defaults enabled) ---
    public static bool Enabled = true;

    // --- Parry tuning ---
    public const int AstartesParryWindow = 14;         // 0.23s precision window
    public const int TerminatorParryWindow = 16;       // 0.27s stalwart window
    public const int AstartesParrySuccessCd = 36;      // 0.60s (> 24t i-frame, prevents passive invuln)
    public const int TerminatorParrySuccessCd = 44;    // 0.73s (> 28t i-frame)
    public const int AstartesParrySuccessIframes = 24; // 0.40s
    public const int TerminatorParrySuccessIframes = 28;
    public const int AstartesParryWhiffRecovery = 20;  // 0.33s guard-break vulnerability
    public const int TerminatorParryWhiffRecovery = 24;
    public const int AstartesParryWhiffCd = 96;        // 1.60s whiff penalty cooldown
    public const int TerminatorParryWhiffCd = 120;     // 2.00s whiff penalty cooldown
    public const float WhiffDamageMultiplier = 1.20f;  // +20% incoming damage if hit during guard-break
    public const float WhiffMoveSpeedPenalty = 0.12f;
    public const int ParryEvadeCdRefund = 24;

    // --- Riposte tuning ---
    public const int AstartesRiposteDuration = 120;    // 2.00s melee counter window
    public const int TerminatorRiposteDuration = 135;  // 2.25s melee counter window
    public const float AstartesRiposteDamageMult = 1.55f;
    public const float TerminatorRiposteDamageMult = 1.70f;
    public const float AstartesRiposteArmorPen = 18f;
    public const float TerminatorRiposteArmorPen = 28f;
    public const float AstartesRiposteKnockbackMult = 1.35f;
    public const float TerminatorRiposteKnockbackMult = 1.55f;
    public const float MaxRiposteProjRange = 240f;     // 15 tiles close-quarters melee proj cap

    // --- 8-Way Vector Evade tuning ---
    public const int AstartesEvadeDuration = 8;        // 0.13s crisp step
    public const int TerminatorEvadeDuration = 7;      // 0.12s heavy armored step
    public const int AstartesEvadeIframes = 6;         // Short active dodge window
    public const int TerminatorEvadeIframes = 5;
    public const int EvadeHitClearanceIframes = 14;    // Single-hit clearance (< cooldown)
    public const int AstartesEvadeCooldown = 72;       // 1.20s
    public const int TerminatorEvadeCooldown = 96;     // 1.60s
    public const float AstartesEvadeSpeed = 13.5f;     // < 16 px/tick so 1-tile walls never tunnel
    public const float TerminatorEvadeSpeed = 11.5f;

    // --- Public / HUD / Testable read-only state ---
    internal PowerSuit ActiveSuit { get; private set; }
    public bool WearingPowerArmor => ActiveSuit != PowerSuit.None;
    public bool IsAstartes => ActiveSuit == PowerSuit.Astartes;
    public bool IsTerminator => ActiveSuit == PowerSuit.Terminator;

    public CounterplayParryStage ParryStage { get; private set; }
    public int ParryTicks { get; private set; }
    public int ParryMaxTicks { get; private set; }
    public bool IsParryActive => ParryStage == CounterplayParryStage.Active && ParryTicks > 0;
    public bool IsParryWhiffRecovering => ParryStage == CounterplayParryStage.WhiffRecovery && ParryTicks > 0;
    public float ParryWindowRatio => ParryMaxTicks > 0 ? MathHelper.Clamp(ParryTicks / (float)ParryMaxTicks, 0f, 1f) : 0f;

    public int ParryCooldown { get; private set; }
    public int ParryCooldownMax { get; private set; }
    public float ParryCooldownRatio => ParryCooldownMax > 0 ? MathHelper.Clamp(ParryCooldown / (float)ParryCooldownMax, 0f, 1f) : 0f;

    public int RiposteTicks { get; private set; }
    public int RiposteMaxTicks { get; private set; }
    public bool RiposteReady => RiposteTicks > 0 && _riposteAvailable && WearingPowerArmor;
    public float RiposteWindowRatio => RiposteMaxTicks > 0 ? MathHelper.Clamp(RiposteTicks / (float)RiposteMaxTicks, 0f, 1f) : 0f;

    public int EvadeTimer { get; private set; }
    public int EvadeDuration { get; private set; }
    public int EvadeIframeTicks { get; private set; }
    public Vector2 EvadeDirection { get; private set; } = Vector2.UnitX;
    public bool IsEvading => EvadeTimer > 0;
    public bool IsEvadeIframeActive => EvadeIframeTicks > 0;
    public float EvadeProgress => EvadeDuration > 0 && IsEvading ? MathHelper.Clamp(1f - EvadeTimer / (float)EvadeDuration, 0f, 1f) : 0f;

    public int EvadeCooldown { get; private set; }
    public int EvadeCooldownMax => IsTerminator ? TerminatorEvadeCooldown : AstartesEvadeCooldown;
    public float EvadeCooldownRatio => EvadeCooldownMax > 0 ? MathHelper.Clamp(EvadeCooldown / (float)EvadeCooldownMax, 0f, 1f) : 0f;

    public bool CounterplayLockedOut => !Enabled || !WearingPowerArmor || !CanUseCounterplayCore;
    public bool CanParryNow => !CounterplayLockedOut && ParryCooldown == 0 && ParryStage == CounterplayParryStage.None && !IsEvading && !IsConflictingMovementActive;
    public bool CanEvadeNow => !CounterplayLockedOut && EvadeCooldown == 0 && !IsEvading && ParryStage == CounterplayParryStage.None && !IsConflictingMovementActive;

    // --- Diagnostic / test counters (never saved, never grant rewards) ---
    public int TotalParriesSucceeded { get; private set; }
    public int TotalParriesWhiffed { get; private set; }
    public int TotalRipostesLanded { get; private set; }
    public int TotalEvadesStarted { get; private set; }
    public int TotalEvadeGrazes { get; private set; }

    // --- Visual telemetry (read by CounterplayDrawLayer on client) ---
    internal int ParryFacing = 1;
    internal int ParryFlashTicks;
    internal int ParryFlashMax = 16;
    internal int ParryReadyPulseTicks;
    internal int EvadeReadyPulseTicks;
    internal int EvadeGrazedTicks;
    internal int RiposteImpactTicks;
    internal int RiposteImpactFacing = 1;
    internal Vector2 RiposteImpactWorld;
    internal PowerSuit RiposteSuit;
    internal readonly Vector2[] EvadeAfterPos = new Vector2[4];
    internal readonly float[] EvadeAfterAlpha = new float[4];

    // --- Private runtime trackers ---
    private PowerSuit _lastSuit;
    private bool _parryKeyHeld;
    private bool _evadeKeyHeld;
    private bool _parryRequestedThisTick;
    private bool _evadeRequestedThisTick;
    private Vector2? _requestedEvadeDir;
    private bool _riposteAvailable;
    private bool _riposteArmedForStrike;
    private int _blockedBumpCueCooldown;
    private bool _parryWasCooling;
    private bool _evadeWasCooling;

    // Server-side network anti-spam guards (separate per op so Start -> Success/Graze within 1-14t never collide)
    private int _serverParryStartCooldown;
    private int _serverParrySuccessCooldown;
    private int _serverParryWhiffCooldown;
    private int _serverEvadeStartCooldown;
    private int _serverEvadeGrazeCooldown;
    private int _serverRiposteNetCooldown;

    private bool CanUseCounterplayCore
    {
        get
        {
            if (Player.dead || Player.ghost || !Player.active)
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

    private bool IsConflictingMovementActive
    {
        get
        {
            var armor = Player.GetModPlayer<PowerArmor>();
            if (armor.IsDashing || armor.IsDiving)
                return true;
            var doctrine = Player.GetModPlayer<DoctrinePlayer>();
            if (doctrine.DashTicks > 0 || doctrine.DivePhase > 0)
                return true;
            return false;
        }
    }

    private static bool IsInputBlocked(Player player)
    {
        if (Main.dedServ || !Main.hasFocus || Main.gameMenu || Main.drawingPlayerChat
            || Main.editSign || Main.editChest || Main.ingameOptionsWindow
            || Main.inFancyUI || PlayerInput.WritingText || Main.blockInput
            || Main.mapFullscreen || PlayerInput.CurrentlyRebinding)
            return true;

        if (player.talkNPC >= 0 || player.sign >= 0 || player.chest != -1)
            return true;

        if (ModContent.GetInstance<ManualSystem>()?.Open == true) return true;
        if (ModContent.GetInstance<DebugPanelSystem>()?.Open == true) return true;
        if (ModContent.GetInstance<DoctrineUISystem>()?.Open == true) return true;
        return false;
    }

    internal PowerSuit DetectCurrentSuit()
    {
        var armor = Player.GetModPlayer<PowerArmor>();
        if (armor.Suit != PowerSuit.None)
            return armor.Suit;
        return DoctrineTargetFilter.DetectEquippedSuit(Player);
    }

    /// <summary>
    /// Pure deterministic 8-way direction resolver (multiples of 45 degrees).
    /// Neutral input falls back to horizontal facing direction.
    /// </summary>
    public static Vector2 ResolveEightWayDirection(bool left, bool right, bool up, bool down, int fallbackFacing)
    {
        int ix = (right ? 1 : 0) - (left ? 1 : 0);
        int iy = (down ? 1 : 0) - (up ? 1 : 0);
        if (ix == 0 && iy == 0)
            ix = fallbackFacing < 0 ? -1 : 1;
        return Vector2.Normalize(new Vector2(ix, iy));
    }

    /// <summary>
    /// Quantizes an arbitrary non-zero vector to the nearest 8-way unit vector.
    /// </summary>
    public static Vector2 QuantizeToEightWay(Vector2 raw, int fallbackFacing)
    {
        if (!float.IsFinite(raw.X) || !float.IsFinite(raw.Y) || raw.LengthSquared() < 0.0001f)
            return new Vector2(fallbackFacing < 0 ? -1 : 1, 0f);
        float angle = MathF.Atan2(raw.Y, raw.X);
        float octant = MathF.Round(angle / MathHelper.PiOver4) * MathHelper.PiOver4;
        return new Vector2(MathF.Cos(octant), MathF.Sin(octant));
    }

    /// <summary>
    /// Computes tile-collision-safe displacement velocity for a single tick of Vector Evade.
    /// Never teleports or mutates position directly; relies strictly on Terraria Collision.TileCollision.
    /// </summary>
    public static Vector2 ComputeBlockedEvadeVelocity(
        Vector2 position,
        int width,
        int height,
        Vector2 desiredVelocity,
        bool fallThrough,
        int gravDir)
    {
        if (!float.IsFinite(desiredVelocity.X) || !float.IsFinite(desiredVelocity.Y))
            return Vector2.Zero;

        int tx = (int)(position.X / 16f);
        int ty = (int)(position.Y / 16f);
        if (!WorldGen.InWorld(tx, ty, 6))
            return Vector2.Zero;

        return Collision.TileCollision(position, desiredVelocity, width, height, fallThrough, fallThrough, gravDir);
    }

    // --- Public testable triggers (enforce exact gameplay & authority rules) ---

    public bool TryTriggerParry()
    {
        ActiveSuit = DetectCurrentSuit();
        if (!CanParryNow)
            return false;

        int facing = Player.direction < 0 ? -1 : 1;
        if (!Main.dedServ && Player.whoAmI == Main.myPlayer && float.IsFinite(Main.MouseWorld.X))
        {
            float dx = Main.MouseWorld.X - Player.Center.X;
            if (MathF.Abs(dx) > 6f)
                facing = dx >= 0f ? 1 : -1;
        }

        StartParry(ActiveSuit, facing, fromNetwork: false);
        return true;
    }

    public bool TryTriggerEvade(Vector2? explicitDirection = null)
    {
        ActiveSuit = DetectCurrentSuit();
        if (!CanEvadeNow)
            return false;

        Vector2 dir = explicitDirection.HasValue
            ? QuantizeToEightWay(explicitDirection.Value, Player.direction)
            : ResolveEightWayDirection(Player.controlLeft, Player.controlRight, Player.controlUp, Player.controlDown, Player.direction);

        return TryStartEvade(ActiveSuit, dir, fromNetwork: false);
    }

    // --- Lifecycle hooks ---

    public override void ResetEffects()
    {
        _riposteArmedForStrike = false;
    }

    public override void OnEnterWorld()
    {
        ResetAllState(clearCooldowns: true);
        _lastSuit = DetectCurrentSuit();
        ActiveSuit = _lastSuit;
    }

    public override void OnRespawn()
    {
        ResetAllState(clearCooldowns: true);
        _lastSuit = DetectCurrentSuit();
        ActiveSuit = _lastSuit;
    }

    public override void UpdateDead()
    {
        ResetAllState(clearCooldowns: false);
    }

    public override void PlayerDisconnect()
    {
        ResetAllState(clearCooldowns: true);
    }

    private void ResetAllState(bool clearCooldowns)
    {
        ParryStage = CounterplayParryStage.None;
        ParryTicks = 0;
        ParryMaxTicks = 0;
        RiposteTicks = 0;
        RiposteMaxTicks = 0;
        _riposteAvailable = false;
        _riposteArmedForStrike = false;
        EvadeTimer = 0;
        EvadeDuration = 0;
        EvadeIframeTicks = 0;
        ParryFlashTicks = 0;
        ParryReadyPulseTicks = 0;
        EvadeReadyPulseTicks = 0;
        EvadeGrazedTicks = 0;
        RiposteImpactTicks = 0;
        _parryRequestedThisTick = false;
        _evadeRequestedThisTick = false;
        _requestedEvadeDir = null;
        _parryKeyHeld = false;
        _evadeKeyHeld = false;
        _blockedBumpCueCooldown = 0;
        _parryWasCooling = false;
        _evadeWasCooling = false;
        Array.Clear(EvadeAfterAlpha);

        if (clearCooldowns)
        {
            ParryCooldown = 0;
            ParryCooldownMax = 0;
            EvadeCooldown = 0;
        }
    }

    // --- Input sampling ---

    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        if (Player.whoAmI != Main.myPlayer || Main.dedServ)
            return;

        if (!Enabled || IsInputBlocked(Player) || Player.dead || Player.ghost)
        {
            _parryKeyHeld = false;
            _evadeKeyHeld = false;
            _parryRequestedThisTick = false;
            _evadeRequestedThisTick = false;
            _requestedEvadeDir = null;
            return;
        }

        bool parryDown = KeyLabels.IsDown(CounterplaySystem.ParryKeyName, Keys.X);
        bool evadeDown = KeyLabels.IsDown(CounterplaySystem.EvadeKeyName, Keys.Z);

        bool parryPressed = parryDown && !_parryKeyHeld;
        bool evadePressed = evadeDown && !_evadeKeyHeld;
        _parryKeyHeld = parryDown;
        _evadeKeyHeld = evadeDown;

        // Avoid firing if clicking directly on interactive HUD / inventory elements.
        if (Main.playerInventory || Player.mouseInterface)
            return;

        if (parryPressed)
            _parryRequestedThisTick = true;

        if (evadePressed)
        {
            _evadeRequestedThisTick = true;
            _requestedEvadeDir = null;
        }
    }

    // --- Equip & Stance stats ---

    public override void PostUpdateEquips()
    {
        ActiveSuit = DetectCurrentSuit();

        // Armor removed or swapped between Astartes <-> Terminator: cancel active maneuvers/riposte
        // immediately, while preserving cooldowns so armor-swapping cannot bypass cooldowns.
        if (ActiveSuit == PowerSuit.None || (_lastSuit != PowerSuit.None && ActiveSuit != _lastSuit))
        {
            bool hadActive = ParryStage != CounterplayParryStage.None || IsEvading || RiposteReady;
            CancelActiveStates(keepCooldowns: true, broadcast: hadActive && Player.whoAmI == Main.myPlayer);
        }
        _lastSuit = ActiveSuit;

        if (!Enabled || ActiveSuit == PowerSuit.None || Player.dead || Player.ghost)
            return;

        // Active Guard-Break whiff recovery cost: slight speed penalty.
        if (IsParryWhiffRecovering)
        {
            Player.moveSpeed = Math.Max(0.5f, Player.moveSpeed - WhiffMoveSpeedPenalty);
        }

        // Riposte melee readiness boost while window is open.
        if (RiposteReady)
        {
            Player.GetAttackSpeed(DamageClass.Melee) += IsTerminator ? 0.12f : 0.18f;
        }

        // Brief fall-damage safety while mid-evade so downward vector evades don't punish with fall damage.
        if (IsEvading)
        {
            Player.noFallDmg = true;
            Player.noKnockback = true;
        }
    }

    // --- Movement & Trigger Execution ---

    public override void PreUpdateMovement()
    {
        if (Player.dead || Player.ghost)
        {
            _parryRequestedThisTick = false;
            _evadeRequestedThisTick = false;
            _requestedEvadeDir = null;
            return;
        }

        ActiveSuit = DetectCurrentSuit();

        // Cancel active maneuvers immediately if locked out (mount, Walker, CC, grapple, armor lost).
        if (!Enabled || ActiveSuit == PowerSuit.None || !CanUseCounterplayCore)
        {
            bool hadActive = ParryStage != CounterplayParryStage.None || IsEvading || RiposteReady;
            if (hadActive)
                CancelActiveStates(keepCooldowns: true, broadcast: Player.whoAmI == Main.myPlayer);
            _parryRequestedThisTick = false;
            _evadeRequestedThisTick = false;
            _requestedEvadeDir = null;
            return;
        }

        // If PowerArmor dash/dive or Doctrine mobility took over, yield movement cleanly.
        if (IsConflictingMovementActive)
        {
            bool broadcastCancel = false;
            if (IsEvading)
            {
                EvadeTimer = 0;
                EvadeDuration = 0;
                EvadeIframeTicks = 0;
                broadcastCancel = true;
            }
            if (ParryStage == CounterplayParryStage.Active)
            {
                // Aborting an active parry into a dash/dive incurs whiff cooldown so parry can't be cancelled freely.
                ParryStage = CounterplayParryStage.None;
                ParryTicks = 0;
                ParryMaxTicks = 0;
                int abortCd = IsTerminator ? TerminatorParryWhiffCd : AstartesParryWhiffCd;
                ParryCooldown = Math.Max(ParryCooldown, abortCd);
                ParryCooldownMax = Math.Max(ParryCooldownMax, abortCd);
                _parryWasCooling = true;
                broadcastCancel = true;
            }
            if (broadcastCancel && Player.whoAmI == Main.myPlayer && Main.netMode == NetmodeID.MultiplayerClient)
                FieldOrders.SendCounterplayCancel();
            _parryRequestedThisTick = false;
            _evadeRequestedThisTick = false;
            _requestedEvadeDir = null;
            return;
        }

        // Consume local player rising-edge requests after all equip/CC/mount checks are finalized.
        bool startedEvadeThisTick = false;
        if (Player.whoAmI == Main.myPlayer)
        {
            if (_parryRequestedThisTick)
            {
                _parryRequestedThisTick = false;
                TryTriggerParry();
            }
            if (_evadeRequestedThisTick)
            {
                _evadeRequestedThisTick = false;
                Vector2? dir = _requestedEvadeDir;
                _requestedEvadeDir = null;
                startedEvadeThisTick = TryTriggerEvade(dir);
            }
        }

        // Drive active 8-way vector evade physics strictly via Player.velocity + Collision.TileCollision.
        // Skip on the launch tick because TryStartEvade already resolved tile-safe velocity for this tick.
        if (IsEvading && !startedEvadeThisTick)
            UpdateEvadeMovement();
    }

    // --- Core Actions ---

    internal void StartParry(PowerSuit suit, int facing, bool fromNetwork)
    {
        if (suit == PowerSuit.None || Player.dead || Player.ghost)
            return;

        bool heavy = suit == PowerSuit.Terminator;
        ParryFacing = facing < 0 ? -1 : 1;
        Player.ChangeDir(ParryFacing);

        ParryStage = CounterplayParryStage.Active;
        ParryMaxTicks = heavy ? TerminatorParryWindow : AstartesParryWindow;
        ParryTicks = ParryMaxTicks;

        // Brace momentum lightly on parry stance start (keeps grounded/air control, prevents skating abuse).
        if (!fromNetwork && Player.whoAmI == Main.myPlayer)
            Player.velocity.X *= 0.72f;

        if (!Main.dedServ)
        {
            BattleEffects.Play("Lock", Player.Center, 0.56f, heavy ? -0.18f : 0.14f, 2);
            Vector2 arcOrigin = Player.Center + new Vector2(ParryFacing * 14f, -2f * Player.gravDir);
            BattleEffects.Sparks(arcOrigin, heavy ? DustID.Electric : DustID.GoldFlame, 5, 2.2f, 0.95f,
                new Vector2(ParryFacing * 1.4f, 0f));
        }

        if (!fromNetwork && Player.whoAmI == Main.myPlayer && Main.netMode == NetmodeID.MultiplayerClient)
            FieldOrders.SendCounterplayParryStart(suit, (sbyte)ParryFacing);
    }

    private void TransitionParryToWhiff(bool fromNetwork)
    {
        bool heavy = ActiveSuit == PowerSuit.Terminator;
        ParryStage = CounterplayParryStage.WhiffRecovery;
        ParryMaxTicks = heavy ? TerminatorParryWhiffRecovery : AstartesParryWhiffRecovery;
        ParryTicks = ParryMaxTicks;

        if (!fromNetwork)
        {
            int whiffCd = heavy ? TerminatorParryWhiffCd : AstartesParryWhiffCd;
            ParryCooldown = whiffCd;
            ParryCooldownMax = whiffCd;
            _parryWasCooling = true;
            TotalParriesWhiffed++;
            Player.velocity.X *= 0.86f;
        }

        if (!Main.dedServ)
        {
            BattleEffects.Play("Servo", Player.Center, 0.44f, heavy ? -0.34f : -0.22f, 2);
            BattleEffects.Sparks(Player.Center + new Vector2(ParryFacing * 10f, 0f), DustID.Smoke, 5, 1.9f, 0.95f);
        }

        if (!fromNetwork && Player.whoAmI == Main.myPlayer && Main.netMode == NetmodeID.MultiplayerClient)
            FieldOrders.SendCounterplayParryWhiff(ActiveSuit);
    }

    internal void ApplyParrySuccess(PowerSuit suit, int facing, bool fromNetwork)
    {
        if (suit == PowerSuit.None || Player.dead || Player.ghost)
            return;

        bool heavy = suit == PowerSuit.Terminator;
        ParryFacing = facing < 0 ? -1 : 1;
        Player.ChangeDir(ParryFacing);

        // Immediately consume active parry window so one press can never multi-parry.
        ParryStage = CounterplayParryStage.None;
        ParryTicks = 0;
        ParryMaxTicks = 0;

        // Open melee Riposte opportunity.
        RiposteSuit = suit;
        RiposteMaxTicks = heavy ? TerminatorRiposteDuration : AstartesRiposteDuration;
        RiposteTicks = RiposteMaxTicks;
        _riposteAvailable = true;
        _riposteArmedForStrike = false;

        ParryFlashMax = 16;
        ParryFlashTicks = ParryFlashMax;

        if (!fromNetwork)
        {
            int cd = heavy ? TerminatorParrySuccessCd : AstartesParrySuccessCd;
            ParryCooldown = cd;
            ParryCooldownMax = cd;
            _parryWasCooling = true;

            // Refund a portion of Vector Evade cooldown to reward crisp counterplay rhythm.
            EvadeCooldown = Math.Max(0, EvadeCooldown - ParryEvadeCdRefund);

            // Strictly bounded post-parry i-frames (< success cooldown, preventing passive invuln).
            int iframes = heavy ? TerminatorParrySuccessIframes : AstartesParrySuccessIframes;
            Player.immune = true;
            Player.SetImmuneTimeForAllTypes(iframes);

            TotalParriesSucceeded++;
        }

        if (!Main.dedServ)
        {
            BattleEffects.Play("Shield", Player.Center, 0.78f, heavy ? -0.12f : 0.20f, 2);
            BattleEffects.Play("Lock", Player.Center, 0.54f, 0.34f, 2);
            BattleEffects.Kick(Player.Center, heavy ? 3.8f : 3.0f, 700f);

            Vector2 sparkPos = Player.Center + new Vector2(ParryFacing * 18f, -2f * Player.gravDir);
            BattleEffects.Sparks(sparkPos, heavy ? DustID.Electric : DustID.GoldFlame, 12, 4.4f, 1.25f,
                new Vector2(ParryFacing * 2.8f, -0.6f));
            BattleEffects.Burst(sparkPos, heavy ? Color.Cyan : Color.Gold, 10, 5.2f);
        }

        if (!fromNetwork && Player.whoAmI == Main.myPlayer && Main.netMode == NetmodeID.MultiplayerClient)
            FieldOrders.SendCounterplayParrySuccess(suit, (sbyte)ParryFacing);
    }

    internal bool TryStartEvade(PowerSuit suit, Vector2 dir, bool fromNetwork)
    {
        if (suit == PowerSuit.None || Player.dead || Player.ghost)
            return false;

        bool heavy = suit == PowerSuit.Terminator;
        dir = QuantizeToEightWay(dir, Player.direction);

        float speed = heavy ? TerminatorEvadeSpeed : AstartesEvadeSpeed;
        if (Player.wet && !Player.ignoreWater)
            speed *= 0.78f;

        // Wall-proof pre-check on owning peer: don't burn cooldown into an immediately solid barrier.
        if (!fromNetwork)
        {
            bool fallThrough = dir.Y > 0.35f;
            Vector2 probed = ComputeBlockedEvadeVelocity(
                Player.position, Player.width, Player.height, dir * speed, fallThrough, (int)Player.gravDir);
            if (probed.LengthSquared() < 2.25f * 2.25f)
            {
                if (!Main.dedServ && _blockedBumpCueCooldown == 0)
                {
                    _blockedBumpCueCooldown = 16;
                    BattleEffects.Play("Step", Player.Center, 0.30f, -0.30f, 1);
                }
                return false;
            }
            Player.velocity = probed;
            Player.gravity = 0f;
        }

        EvadeDirection = dir;
        EvadeDuration = heavy ? TerminatorEvadeDuration : AstartesEvadeDuration;
        EvadeTimer = EvadeDuration;
        EvadeIframeTicks = fromNetwork ? 0 : (heavy ? TerminatorEvadeIframes : AstartesEvadeIframes);

        if (MathF.Abs(dir.X) > 0.1f)
            Player.ChangeDir(dir.X >= 0f ? 1 : -1);

        Player.fallStart = (int)(Player.position.Y / 16f);
        Player.dashDelay = Math.Max(Player.dashDelay, EvadeDuration + 8);

        if (!fromNetwork)
        {
            EvadeCooldown = heavy ? TerminatorEvadeCooldown : AstartesEvadeCooldown;
            _evadeWasCooling = true;
            TotalEvadesStarted++;
        }

        if (!Main.dedServ)
        {
            for (int i = EvadeAfterPos.Length - 1; i > 0; i--)
            {
                EvadeAfterPos[i] = EvadeAfterPos[i - 1];
                EvadeAfterAlpha[i] = EvadeAfterAlpha[i - 1] * 0.68f;
            }
            EvadeAfterPos[0] = Player.position;
            EvadeAfterAlpha[0] = 0.78f;

            BattleEffects.Play("Blink", Player.Center, 0.46f, heavy ? -0.22f : 0.16f, 2);
            BattleEffects.Play("Boost", Player.Center, 0.42f, heavy ? -0.18f : 0.24f, 2);
            BattleEffects.Sparks(Player.Center, heavy ? DustID.Electric : DustID.IceTorch, 7, 2.8f, 1.05f, -dir * 3.8f);
        }

        if (!fromNetwork && Player.whoAmI == Main.myPlayer && Main.netMode == NetmodeID.MultiplayerClient)
            FieldOrders.SendCounterplayEvadeStart(suit, dir);

        return true;
    }

    private void UpdateEvadeMovement()
    {
        EvadeTimer--;

        // In multiplayer, only the owning peer drives movement velocity & tile collision;
        // remote peers just advance visual afterimages while tML syncs authoritative position.
        if (Player.whoAmI == Main.myPlayer)
        {
            bool heavy = ActiveSuit == PowerSuit.Terminator;
            float speed = heavy ? TerminatorEvadeSpeed : AstartesEvadeSpeed;
            if (Player.wet && !Player.ignoreWater)
                speed *= 0.78f;

            bool fallThrough = EvadeDirection.Y > 0.35f;

            if (EvadeTimer > 1)
            {
                Vector2 desired = EvadeDirection * speed;
                Vector2 safeVel = ComputeBlockedEvadeVelocity(
                    Player.position, Player.width, Player.height, desired, fallThrough, (int)Player.gravDir);

                // If a solid wall/floor/ceiling absorbed >75% of our vector, end evade cleanly on contact.
                float desiredLen = desired.Length();
                if (desiredLen > 0.1f && safeVel.Length() < desiredLen * 0.25f)
                {
                    Player.velocity = safeVel;
                    EvadeTimer = 0;
                    EvadeIframeTicks = 0;
                    if (!Main.dedServ)
                        BattleEffects.Sparks(Player.Center + EvadeDirection * 12f, DustID.Smoke, 4, 1.8f, 0.9f);
                    return;
                }

                Player.velocity = safeVel;
                Player.gravity = 0f;
                if (MathF.Abs(EvadeDirection.X) > 0.1f)
                    Player.direction = EvadeDirection.X >= 0f ? 1 : -1;
            }
            else
            {
                // Controlled athletic exit damping: no floating, no vertical height exploit.
                Player.velocity.X *= heavy ? 0.62f : 0.68f;
                Player.velocity.Y *= 0.60f;
                if (Player.velocity.Y < -5.5f)
                    Player.velocity.Y = -5.5f;
            }

            Player.fallStart = (int)(Player.position.Y / 16f);
        }

        if (!Main.dedServ && EvadeTimer % 2 == 0)
        {
            for (int i = EvadeAfterPos.Length - 1; i > 0; i--)
            {
                EvadeAfterPos[i] = EvadeAfterPos[i - 1];
                EvadeAfterAlpha[i] = EvadeAfterAlpha[i - 1] * 0.68f;
            }
            EvadeAfterPos[0] = Player.position;
            EvadeAfterAlpha[0] = 0.72f;
        }
    }

    internal void ApplyEvadeGraze(PowerSuit suit, bool fromNetwork)
    {
        if (suit == PowerSuit.None || Player.dead || Player.ghost)
            return;

        bool heavy = suit == PowerSuit.Terminator;
        EvadeIframeTicks = 0;
        EvadeGrazedTicks = 14;

        if (!fromNetwork)
        {
            Player.immune = true;
            Player.SetImmuneTimeForAllTypes(EvadeHitClearanceIframes);
            TotalEvadeGrazes++;
        }

        if (!Main.dedServ)
        {
            BattleEffects.Play("Blink", Player.Center, 0.54f, heavy ? 0.05f : 0.30f, 2);
            BattleEffects.Sparks(Player.Center, heavy ? DustID.Electric : DustID.GoldFlame, 8, 3.4f, 1.1f);
        }

        if (!fromNetwork && Player.whoAmI == Main.myPlayer && Main.netMode == NetmodeID.MultiplayerClient)
            FieldOrders.SendCounterplayEvadeGraze(suit);
    }

    internal void ApplyRiposteVisual(PowerSuit suit, Vector2 impactWorld, int facing)
    {
        RiposteTicks = 0;
        RiposteMaxTicks = 0;
        _riposteAvailable = false;
        _riposteArmedForStrike = false;

        RiposteSuit = suit;
        RiposteImpactWorld = impactWorld;
        RiposteImpactFacing = facing < 0 ? -1 : 1;
        RiposteImpactTicks = 14;

        if (!Main.dedServ)
        {
            bool heavy = suit == PowerSuit.Terminator;
            BattleEffects.Play("Cleave", impactWorld, 0.76f, heavy ? -0.18f : 0.12f, 2);
            BattleEffects.Play("Hammer", impactWorld, heavy ? 0.56f : 0.34f, heavy ? -0.10f : 0.22f, 2);
            BattleEffects.Kick(impactWorld, heavy ? 4.6f : 3.4f, 760f);
            BattleEffects.Sparks(impactWorld, heavy ? DustID.Electric : DustID.GoldFlame, 14, 5.2f, 1.3f,
                new Vector2(RiposteImpactFacing * 2.5f, -0.8f));
            BattleEffects.Burst(impactWorld, heavy ? Color.Cyan : Color.Gold, 12, 6.2f);
        }
    }

    internal void CancelActiveStates(bool keepCooldowns, bool broadcast)
    {
        bool hadActive = ParryStage != CounterplayParryStage.None || IsEvading || RiposteReady;
        ParryStage = CounterplayParryStage.None;
        ParryTicks = 0;
        ParryMaxTicks = 0;
        EvadeTimer = 0;
        EvadeDuration = 0;
        EvadeIframeTicks = 0;
        RiposteTicks = 0;
        RiposteMaxTicks = 0;
        _riposteAvailable = false;
        _riposteArmedForStrike = false;

        if (!keepCooldowns)
        {
            ParryCooldown = 0;
            ParryCooldownMax = 0;
            EvadeCooldown = 0;
        }

        if (hadActive && broadcast && Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
            FieldOrders.SendCounterplayCancel();
    }

    // --- Enemy attack qualification (prevents farming riposte/i-frames/oaths on environmental hazards) ---

    internal static bool IsEnvironmentalTrapProjectile(int projType) => projType is
        ProjectileID.PoisonDart or
        ProjectileID.PoisonDartTrap or
        ProjectileID.SpearTrap or
        ProjectileID.SpikyBallTrap or
        ProjectileID.FlamethrowerTrap or
        ProjectileID.GeyserTrap or
        ProjectileID.Boulder or
        ProjectileID.MiniBoulder or
        ProjectileID.BouncyBoulder or
        ProjectileID.LifeCrystalBoulder or
        ProjectileID.RollingCactus or
        ProjectileID.RollingCactusSpike or
        ProjectileID.GasTrap or
        ProjectileID.Explosives or
        ProjectileID.Landmine or
        ProjectileID.TNTBarrel;

    internal static bool IsEnemyCombatAttack(PlayerDeathReason source)
    {
        if (source == null)
            return false;

        int npcIdx = source.SourceNPCIndex;
        if ((uint)npcIdx < Main.maxNPCs)
        {
            NPC npc = Main.npc[npcIdx];
            return npc != null
                && npc.type > NPCID.None
                && !npc.friendly
                && !npc.townNPC
                && !npc.CountsAsACritter
                && !NPCID.Sets.CountsAsCritter[npc.type]
                && npc.type != NPCID.TargetDummy;
        }

        int projIdx = source.SourceProjectileLocalIndex;
        int projType = source.SourceProjectileType;
        if ((uint)projIdx < Main.maxProjectiles)
        {
            Projectile proj = Main.projectile[projIdx];
            if (proj == null || proj.type <= ProjectileID.None)
                return false;
            if (!proj.active && projType > 0 && proj.type != projType)
                return false;
            return proj.hostile
                && !proj.friendly
                && !proj.trap
                && !IsEnvironmentalTrapProjectile(proj.type);
        }

        if (projType > 0 && source.SourcePlayerIndex < 0 && !IsEnvironmentalTrapProjectile(projType))
            return true;

        return false;
    }

    // --- tML Player Damage Callbacks (runs strictly on owning peer in MP / SP) ---

    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (!Enabled || !CanUseCounterplayCore || ActiveSuit == PowerSuit.None)
            return false;

        // Respect PvP fairness, never negate non-dodgeable damage (plasma meltdown, DoTs),
        // and only counterplay genuine enemy attacks (never spikes, lava, fall, hellstone, traps, or self-explosives).
        if (info.PvP || !info.Dodgeable || info.Damage < 1 || !IsEnemyCombatAttack(info.DamageSource))
            return false;

        // Priority 1: Active Precision Parry (runs BEFORE Terminator's Iron Halo ConsumableDodge!).
        if (IsParryActive)
        {
            int facing = ParryFacing;
            if (info.DamageSource.TryGetCausingEntity(out Entity causer) && causer != null)
            {
                float dx = causer.Center.X - Player.Center.X;
                if (MathF.Abs(dx) > 4f)
                    facing = dx >= 0f ? 1 : -1;
            }
            ApplyParrySuccess(ActiveSuit, facing, fromNetwork: false);
            return true;
        }

        // Priority 2: Short Vector Evade active dodge window (single-hit clearance, preserves Iron Halo).
        if (IsEvadeIframeActive)
        {
            ApplyEvadeGraze(ActiveSuit, fromNetwork: false);
            return true;
        }

        // Otherwise return false so Terminator Iron Halo (ConsumableDodge) and vanilla hurt proceed normally.
        return false;
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (!Enabled || ActiveSuit == PowerSuit.None || !IsParryWhiffRecovering)
            return;
        if (modifiers.PvP || !modifiers.Dodgeable)
            return;

        // Concrete guard-break penalty when caught during missed-parry recovery.
        modifiers.IncomingDamageMultiplier *= WhiffDamageMultiplier;
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        // Only runs if the hit actually landed (was not dodged by Iron Halo or anything else).
        if (IsParryWhiffRecovering && !info.PvP && info.Dodgeable)
        {
            ParryStage = CounterplayParryStage.None;
            ParryTicks = 0;
            ParryMaxTicks = 0;

            if (!Main.dedServ)
            {
                BattleEffects.Play("Step", Player.Center, 0.62f, -0.32f, 2);
                BattleEffects.Sparks(Player.Center, DustID.Torch, 8, 3.6f, 1.15f);
            }
        }
    }

    // --- Melee Riposte Callbacks (atomic 1-strike empowerment via native StrikeNPC pipeline) ---

    private bool IsValidRiposteTarget(NPC target)
    {
        if (target == null || !target.active || target.friendly || target.dontTakeDamage)
            return false;
        if (target.immortal && target.type != NPCID.TargetDummy)
            return false;
        if (target.CountsAsACritter || NPCID.Sets.CountsAsCritter[target.type])
            return false;
        // Allow TargetDummy for player visual practice (excluded from combat stats);
        // real combat enemies have lifeMax > 5.
        return target.type == NPCID.TargetDummy || target.lifeMax > 5;
    }

    private bool IsQualifyingRiposteProjectile(Projectile proj, NPC target)
    {
        if (proj == null || !proj.active || proj.owner != Player.whoAmI)
            return false;
        if (!proj.DamageType.CountsAsClass(DamageClass.Melee))
            return false;

        // Exclude thruster shockwaves and legion doctrine projectiles so they never steal a weapon riposte.
        int t = proj.type;
        if (t == ModContent.ProjectileType<ThrusterDashWake>()
            || t == ModContent.ProjectileType<ThrusterSlamWave>()
            || t == ModContent.ProjectileType<ThrusterGroundRipple>()
            || FieldOrders.IsAllowedDoctrineProjectile(t))
            return false;

        Vector2 nearest = target.Hitbox.ClosestPointInRect(Player.Center);
        return Vector2.DistanceSquared(Player.Center, nearest) <= MaxRiposteProjRange * MaxRiposteProjRange;
    }

    private void ArmRiposteModifiers(ref NPC.HitModifiers modifiers)
    {
        bool heavy = RiposteSuit == PowerSuit.Terminator || IsTerminator;
        modifiers.SetCrit();
        modifiers.SourceDamage *= heavy ? TerminatorRiposteDamageMult : AstartesRiposteDamageMult;
        modifiers.ArmorPenetration += heavy ? TerminatorRiposteArmorPen : AstartesRiposteArmorPen;
        modifiers.Knockback *= heavy ? TerminatorRiposteKnockbackMult : AstartesRiposteKnockbackMult;
        _riposteArmedForStrike = true;
    }

    private void CompleteRiposteStrike(NPC target, int hitDirection)
    {
        if (!_riposteArmedForStrike)
            return;

        _riposteArmedForStrike = false;
        PowerSuit suit = RiposteSuit != PowerSuit.None ? RiposteSuit : ActiveSuit;
        bool heavy = suit == PowerSuit.Terminator;
        bool isDummy = target.type == NPCID.TargetDummy;

        // Standard vanilla debuff synced automatically by tML (skip practice dummies).
        if (target.active && !isDummy)
            target.AddBuff(heavy ? BuffID.Electrified : BuffID.OnFire3, heavy ? 180 : 150);

        int facing = hitDirection != 0 ? hitDirection : (target.Center.X >= Player.Center.X ? 1 : -1);
        if (!isDummy)
            TotalRipostesLanded++;
        ApplyRiposteVisual(suit, target.Center, facing);

        if (Player.whoAmI == Main.myPlayer && Main.netMode == NetmodeID.MultiplayerClient)
            FieldOrders.SendCounterplayRiposteStrike(suit, target.Center, (sbyte)facing);
    }

    public override void ModifyHitNPCWithItem(Item item, NPC target, ref NPC.HitModifiers modifiers)
    {
        _riposteArmedForStrike = false;
        if (!Enabled || !RiposteReady || item == null)
            return;
        if (!item.DamageType.CountsAsClass(DamageClass.Melee))
            return;
        if (!IsValidRiposteTarget(target))
            return;

        ArmRiposteModifiers(ref modifiers);
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (_riposteArmedForStrike)
            CompleteRiposteStrike(target, hit.HitDirection);
    }

    public override void ModifyHitNPCWithProj(Projectile proj, NPC target, ref NPC.HitModifiers modifiers)
    {
        _riposteArmedForStrike = false;
        if (!Enabled || !RiposteReady)
            return;
        if (!IsValidRiposteTarget(target) || !IsQualifyingRiposteProjectile(proj, target))
            return;

        ArmRiposteModifiers(ref modifiers);
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (_riposteArmedForStrike)
            CompleteRiposteStrike(target, hit.HitDirection);
    }

    // --- End-of-tick timers & visual decay ---

    public override void PostUpdate()
    {
        _riposteArmedForStrike = false;

        if (_blockedBumpCueCooldown > 0) _blockedBumpCueCooldown--;
        if (_serverParryStartCooldown > 0) _serverParryStartCooldown--;
        if (_serverParrySuccessCooldown > 0) _serverParrySuccessCooldown--;
        if (_serverParryWhiffCooldown > 0) _serverParryWhiffCooldown--;
        if (_serverEvadeStartCooldown > 0) _serverEvadeStartCooldown--;
        if (_serverEvadeGrazeCooldown > 0) _serverEvadeGrazeCooldown--;
        if (_serverRiposteNetCooldown > 0) _serverRiposteNetCooldown--;

        if (ParryFlashTicks > 0) ParryFlashTicks--;
        if (ParryReadyPulseTicks > 0) ParryReadyPulseTicks--;
        if (EvadeReadyPulseTicks > 0) EvadeReadyPulseTicks--;
        if (EvadeGrazedTicks > 0) EvadeGrazedTicks--;
        if (RiposteImpactTicks > 0) RiposteImpactTicks--;

        for (int i = 0; i < EvadeAfterAlpha.Length; i++)
        {
            if (EvadeAfterAlpha[i] > 0f)
                EvadeAfterAlpha[i] = Math.Max(0f, EvadeAfterAlpha[i] - 0.11f);
        }

        if (EvadeIframeTicks > 0)
            EvadeIframeTicks--;

        if (ParryCooldown > 0)
        {
            ParryCooldown--;
            if (ParryCooldown == 0 && _parryWasCooling)
            {
                _parryWasCooling = false;
                if (!Main.dedServ && Player.whoAmI == Main.myPlayer && WearingPowerArmor && !Player.dead && !Player.ghost)
                {
                    ParryReadyPulseTicks = 12;
                    BattleEffects.Play("Ready", Player.Center, 0.28f, 0.28f, 1);
                }
            }
        }

        if (EvadeCooldown > 0)
        {
            EvadeCooldown--;
            if (EvadeCooldown == 0 && _evadeWasCooling)
            {
                _evadeWasCooling = false;
                if (!Main.dedServ && Player.whoAmI == Main.myPlayer && WearingPowerArmor && !Player.dead && !Player.ghost)
                {
                    EvadeReadyPulseTicks = 12;
                    BattleEffects.Play("Ready", Player.Center, 0.26f, 0.42f, 1);
                }
            }
        }

        if (RiposteTicks > 0)
        {
            RiposteTicks--;
            if (RiposteTicks == 0)
            {
                _riposteAvailable = false;
                RiposteMaxTicks = 0;
            }
        }

        if (ParryStage == CounterplayParryStage.Active)
        {
            ParryTicks--;
            if (ParryTicks <= 0)
            {
                // Active guard window expired without intercepting an attack -> enter guard-break whiff recovery!
                if (Player.whoAmI == Main.myPlayer || Main.netMode == NetmodeID.SinglePlayer)
                    TransitionParryToWhiff(fromNetwork: false);
                else
                    ParryStage = CounterplayParryStage.None;
            }
        }
        else if (ParryStage == CounterplayParryStage.WhiffRecovery)
        {
            ParryTicks--;
            if (ParryTicks <= 0)
            {
                ParryStage = CounterplayParryStage.None;
                ParryMaxTicks = 0;
            }
        }
    }

    // --- Server-side rate-limit helpers (called by FieldOrders.ReceiveCounterplay) ---

    internal bool ServerAllowParryStart(int minInterval)
    {
        if (_serverParryStartCooldown > 0)
            return false;
        _serverParryStartCooldown = minInterval;
        return true;
    }

    internal bool ServerAllowParrySuccess(int minInterval)
    {
        if (_serverParrySuccessCooldown > 0)
            return false;
        _serverParrySuccessCooldown = minInterval;
        return true;
    }

    internal bool ServerAllowParryWhiff(int minInterval)
    {
        if (_serverParryWhiffCooldown > 0)
            return false;
        _serverParryWhiffCooldown = minInterval;
        return true;
    }

    internal bool ServerAllowEvadeStart(int minInterval)
    {
        if (_serverEvadeStartCooldown > 0)
            return false;
        _serverEvadeStartCooldown = minInterval;
        return true;
    }

    internal bool ServerAllowEvadeGraze(int minInterval)
    {
        if (_serverEvadeGrazeCooldown > 0)
            return false;
        _serverEvadeGrazeCooldown = minInterval;
        return true;
    }

    internal bool ServerAllowRipostePacket(int minInterval)
    {
        if (_serverRiposteNetCooldown > 0)
            return false;
        _serverRiposteNetCooldown = minInterval;
        return true;
    }

    internal void ClientReceiveWhiff(PowerSuit suit)
    {
        if (suit == PowerSuit.None || Player.dead || Player.ghost)
            return;
        ActiveSuit = suit;
        TransitionParryToWhiff(fromNetwork: true);
    }
}
