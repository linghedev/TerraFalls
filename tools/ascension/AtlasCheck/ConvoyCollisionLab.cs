using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Common.Commands;
using Warhammer40kMod.Content.Items.Ammo;
using Warhammer40kMod.Content.Items.Materials;

namespace AtlasCheck;

/// <summary>
/// Tiny invisible test-only friendly projectile used by Check.TestCollision() to drive
/// deterministic custom Colliding (true / false / null) and CanDamage paths against
/// Stage 3 Convoy Bio-Nodes without affecting NPCs or shipping mod content.
/// </summary>
public sealed class ConvoyCollisionProbeProj : ModProjectile
{
    internal const int ModeCustomTrue = 1;
    internal const int ModeCustomFalse = 2;
    internal const int ModeFallbackNull = 3;

    internal int CollidingCalls;
    internal int CollidingTrueReturns;
    internal int CollidingFalseReturns;
    internal int CollidingNullReturns;
    internal bool SawExpectedTargetRect;
    internal Rectangle ExpectedTargetRect;

    public override string Texture => "Terraria/Images/MagicPixel";

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Generic;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 60;
        Projectile.alpha = 255;
        Projectile.hide = true;
    }

    public override void AI()
    {
        Projectile.velocity = Vector2.Zero;
    }

    public override bool? CanDamage() => Projectile.localAI[0] >= 1f ? false : null;

    // Never interact with NPCs so penetration and world actors remain unaffected.
    public override bool? CanHitNPC(NPC target) => false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        CollidingCalls++;
        if (ExpectedTargetRect.Width > 0 && targetHitbox == ExpectedTargetRect)
            SawExpectedTargetRect = true;

        int mode = (int)Projectile.ai[0];
        if (mode == ModeCustomTrue)
        {
            bool hit = targetHitbox.Contains((int)Projectile.ai[1], (int)Projectile.ai[2]);
            if (hit) CollidingTrueReturns++;
            else CollidingFalseReturns++;
            return hit;
        }

        if (mode == ModeCustomFalse)
        {
            CollidingFalseReturns++;
            return false;
        }

        if (mode == ModeFallbackNull)
        {
            CollidingNullReturns++;
            return null;
        }

        return null;
    }

    public override bool PreDraw(ref Color lightColor) => false;
}

public sealed partial class Check
{
    private const int ConvoyCol_Channel = 6;
    private const int ConvoyCol_VictoryBit = 7;
    private const int ConvoyCol_CmdThrottleWait = 15;

    private sealed class ConvoyCol_CommandCaller(Player player) : CommandCaller
    {
        public CommandType CommandType => CommandType.Chat;
        public Player Player => player;
        public void Reply(string text, Color color = default) { }
    }

    private sealed class ConvoyCol_Reflection
    {
        public readonly MethodInfo SetStageProgress;
        public readonly MethodInfo GetUnitCount;
        public readonly MethodInfo SetUnitCount;
        public readonly MethodInfo GetWaypointCount;
        public readonly MethodInfo GetOpAnchor;
        public readonly FieldInfo UnitsField;
        public readonly FieldInfo ShellsField;
        public readonly FieldInfo WaypointsField;
        public readonly FieldInfo SpawnTimerField;
        public readonly FieldInfo OperationTaintedField;
        public readonly MethodInfo ClearBioNodeHitTracking;
        public readonly MethodInfo GetBioNodeHitbox;
        public readonly MethodInfo CanOwnerReachTarget;
        public readonly MethodInfo FinishOperation;
        public readonly MethodInfo ConquestUpdatePractice;
        public readonly MethodInfo ConquestGetAssisted;

        public readonly FieldInfo WpPosField;
        public readonly FieldInfo WpNodeHpField;
        public readonly FieldInfo WpNodeMaxHpField;
        public readonly FieldInfo WpNodeHitCooldownField;
        public readonly FieldInfo WpReachedField;

        public bool Valid =>
            SetStageProgress != null
            && GetUnitCount != null
            && SetUnitCount != null
            && GetWaypointCount != null
            && GetOpAnchor != null
            && UnitsField != null
            && ShellsField != null
            && WaypointsField != null
            && SpawnTimerField != null
            && OperationTaintedField != null
            && ClearBioNodeHitTracking != null
            && GetBioNodeHitbox != null
            && CanOwnerReachTarget != null
            && FinishOperation != null
            && ConquestUpdatePractice != null
            && ConquestGetAssisted != null
            && WpPosField != null
            && WpNodeHpField != null
            && WpNodeMaxHpField != null
            && WpNodeHitCooldownField != null
            && WpReachedField != null;

        public ConvoyCol_Reflection()
        {
            const BindingFlags InstAll = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            const BindingFlags StaticNonPub = BindingFlags.Static | BindingFlags.NonPublic;

            Type sys = typeof(ConvoySystem);
            SetStageProgress = sys.GetProperty("StageProgress", InstAll)?.GetSetMethod(nonPublic: true);
            GetUnitCount = sys.GetProperty("UnitCount", InstAll)?.GetGetMethod(nonPublic: true);
            SetUnitCount = sys.GetProperty("UnitCount", InstAll)?.GetSetMethod(nonPublic: true);
            GetWaypointCount = sys.GetProperty("WaypointCount", InstAll)?.GetGetMethod(nonPublic: true);
            GetOpAnchor = sys.GetProperty("OpAnchor", InstAll)?.GetGetMethod(nonPublic: true);

            UnitsField = sys.GetField("Units", InstAll);
            ShellsField = sys.GetField("Shells", InstAll);
            WaypointsField = sys.GetField("Waypoints", InstAll);
            SpawnTimerField = sys.GetField("_spawnTimer", InstAll);
            OperationTaintedField = sys.GetField("_operationTainted", InstAll);

            ClearBioNodeHitTracking = sys.GetMethod("ClearBioNodeHitTracking", InstAll);
            GetBioNodeHitbox = sys.GetMethod("GetBioNodeHitbox", StaticNonPub);
            CanOwnerReachTarget = sys.GetMethod("CanOwnerReachTarget", StaticNonPub);
            FinishOperation = sys.GetMethod("FinishOperation", InstAll);

            Type conq = typeof(Conquest);
            ConquestUpdatePractice = conq.GetMethod("UpdatePractice", StaticNonPub);
            ConquestGetAssisted = conq.GetProperty("Assisted", StaticNonPub)?.GetGetMethod(nonPublic: true);

            Type wpType = WaypointsField?.FieldType.GetElementType();
            if (wpType != null)
            {
                WpPosField = wpType.GetField("Pos", InstAll);
                WpNodeHpField = wpType.GetField("NodeHp", InstAll);
                WpNodeMaxHpField = wpType.GetField("NodeMaxHp", InstAll);
                WpNodeHitCooldownField = wpType.GetField("NodeHitCooldown", InstAll);
                WpReachedField = wpType.GetField("Reached", InstAll);
            }
        }

        public void SetProgress(ConvoySystem sys, byte stage) => SetStageProgress.Invoke(sys, [stage]);
        public int WaypointCount(ConvoySystem sys) => (int)GetWaypointCount.Invoke(sys, null);
        public Vector2 OpAnchor(ConvoySystem sys) => (Vector2)GetOpAnchor.Invoke(sys, null);
        public bool IsOperationTainted(ConvoySystem sys) => (bool)OperationTaintedField.GetValue(sys);
        public bool IsConquestAssisted() => (bool)ConquestGetAssisted.Invoke(null, null);
        public void RunUpdatePractice() => ConquestUpdatePractice.Invoke(null, null);
        public void InvokeFinishOperation(ConvoySystem sys, bool won, bool announceDefault = true) =>
            FinishOperation.Invoke(sys, [won, announceDefault]);
        public void ResetBioNodeTracking(ConvoySystem sys) => ClearBioNodeHitTracking.Invoke(sys, null);

        public void IsolateStage3ForNodeTests(ConvoySystem sys)
        {
            if (UnitsField.GetValue(sys) is Array units)
                Array.Clear(units);
            if (ShellsField.GetValue(sys) is Array shells)
                Array.Clear(shells);
            SetUnitCount.Invoke(sys, [0]);
            SpawnTimerField.SetValue(sys, 1_000_000);
        }

        public (Vector2 Pos, int Hp, int MaxHp, Rectangle Hitbox) ReadWaypoint(ConvoySystem sys, int index)
        {
            Array arr = (Array)WaypointsField.GetValue(sys);
            object wp = arr.GetValue(index);
            Vector2 pos = (Vector2)WpPosField.GetValue(wp);
            int hp = (int)WpNodeHpField.GetValue(wp);
            int maxHp = (int)WpNodeMaxHpField.GetValue(wp);
            Rectangle rect = (Rectangle)GetBioNodeHitbox.Invoke(null, [wp]);
            return (pos, hp, maxHp, rect);
        }

        public void ResetAllLivingNodesToFull(ConvoySystem sys)
        {
            Array arr = (Array)WaypointsField.GetValue(sys);
            int count = WaypointCount(sys);
            for (int i = 0; i < count; i++)
            {
                object wp = arr.GetValue(i);
                int maxHp = (int)WpNodeMaxHpField.GetValue(wp);
                if (maxHp > 0)
                {
                    WpNodeHpField.SetValue(wp, maxHp);
                    WpNodeHitCooldownField.SetValue(wp, 0);
                    WpReachedField.SetValue(wp, false);
                    arr.SetValue(wp, i);
                }
            }
        }

        public bool CanOwnerReach(Player owner, Rectangle targetRect) =>
            (bool)CanOwnerReachTarget.Invoke(null, [owner, targetRect]);
    }

    private IEnumerable<int> TestCollision()
    {
        ConvoySystem convoy = ConvoySystem.Current;
        Vector2 site0 = Conquest.Site(0);
        Vector2 site3 = Conquest.Site(3);
        var refl = new ConvoyCol_Reflection();
        WarhammerCommand whCmd = ModLoader.GetMod("Warhammer40kMod")?.GetContent<WarhammerCommand>().FirstOrDefault();

        Log("convoy_collision_lab_start", new
        {
            mode = Mode ?? "",
            clean = Conquest.Clean(P),
            busy = Conquest.Busy,
            site0 = new[] { (int)site0.X, (int)site0.Y },
            site3 = new[] { (int)site3.X, (int)site3.Y },
            reflectionValid = refl.Valid,
            commandFound = whCmd != null,
            aids = "In-memory StageProgress staging for Stage 3 node tests, unit/spawn isolation (UnitCount=0, _spawnTimer=1e6) so only probe projectiles damage Bio-Nodes, invisible test-only ModProjectile, no save or tile writes."
        });

        bool prereqOk = Conquest.Clean(P)
            && convoy != null
            && ReferenceEquals(Conquest.Module(ConvoyCol_Channel), convoy)
            && site0 != Vector2.Zero
            && site3 != Vector2.Zero
            && refl.Valid
            && whCmd != null;

        Checkpoint("convoy_col_prereq", prereqOk,
            $"Clean={Conquest.Clean(P)} ConvoyWired={convoy != null && ReferenceEquals(Conquest.Module(ConvoyCol_Channel), convoy)} Site0={site0 != Vector2.Zero} Site3={site3 != Vector2.Zero} Reflection={refl.Valid} Cmd={whCmd != null}");
        if (!prereqOk)
            yield break;

        byte origStageProgress = convoy.StageProgress;
        string activeDebugToggle = null;
        var caller = new ConvoyCol_CommandCaller(P);
        void ToggleDebug(string key) => whCmd.Action(caller, "/wh40k " + key, [key]);

        try
        {
            // Wait for any transient busy state before starting.
            for (int t = 0; t < 240 && (Conquest.Busy || convoy.Mode != ConvoyMode.None); t++)
                yield return 1;

            ClearFoes();
            ConvoyCol_ClearProbeProjectiles();

            // =================================================================
            // PART 1: Real Stage 3 Bio-Node Damage Path (EvaluateBioNodeCombatHits)
            // =================================================================

            Vector2 anchor3 = ConvoyCol_SnapFloor(site3);
            Move(anchor3);
            for (int i = 0; i < ConvoyCol_CmdThrottleWait; i++)
                yield return 1;

            // Stage in-memory StageProgress = 2 (restored after Part 1) and launch Stage 3 via real Conquest.Send.
            refl.SetProgress(convoy, 2);
            Conquest.Send(ConvoyCol_Channel, 0, 0);
            yield return 1;
            yield return 1;

            bool stage3Started = convoy.Mode == ConvoyMode.Operation
                && convoy.ActiveStage == 2
                && convoy.BioNodesTotal >= 2;

            if (stage3Started)
                refl.IsolateStage3ForNodeTests(convoy);

            // Allow real Briefing -> Active transition (120 ticks) with units/spawns isolated.
            for (int t = 0; t < 160 && convoy.Mode == ConvoyMode.Operation && convoy.OpPhase == ConvoyStagePhase.Briefing; t++)
            {
                Move(anchor3);
                yield return 1;
            }

            bool stage3Active = stage3Started
                && convoy.Mode == ConvoyMode.Operation
                && convoy.ActiveStage == 2
                && convoy.OpPhase == ConvoyStagePhase.Active
                && refl.WaypointCount(convoy) >= 2;

            Vector2 opAnchor = stage3Active ? refl.OpAnchor(convoy) : Vector2.Zero;
            var wp0 = stage3Active ? refl.ReadWaypoint(convoy, 0) : default;

            Vector2 clearFeet = default, blockedFeet = default;
            bool blockedHasFloor = false;
            bool foundClear = stage3Active && ConvoyCol_TryFindClearLoSFeet(opAnchor, wp0.Pos, wp0.Hitbox, out clearFeet);
            bool foundBlocked = stage3Active && ConvoyCol_TryFindBlockedLoSFeet(opAnchor, wp0.Pos, wp0.Hitbox, out blockedFeet, out blockedHasFloor);

            Checkpoint("convoy_col_stage3_ready", stage3Active && wp0.MaxHp > 0 && wp0.Hitbox.Width == 60 && wp0.Hitbox.Height == 66 && foundClear,
                $"Active={stage3Active} Phase={convoy.OpPhase} Nodes={convoy.BioNodesTotal} Node0Hp={wp0.Hp}/{wp0.MaxHp} Rect={wp0.Hitbox} ClearLoS={foundClear} BlockedLoS={foundBlocked}(floor={blockedHasFloor})");

            if (stage3Active && foundClear)
            {
                Rectangle node0Rect = wp0.Hitbox;
                Vector2 node0Center = node0Rect.Center.ToVector2();
                Vector2 farPos = ConvoyCol_PickDisjointPos(convoy, refl, node0Rect);

                // ----- Case 1: Custom Colliding => true while physical AABB misses -----
                ConvoyCol_ClearProbeProjectiles();
                refl.ResetAllLivingNodesToFull(convoy);
                refl.ResetBioNodeTracking(convoy);
                Move(clearFeet);

                int hp0Before = refl.ReadWaypoint(convoy, 0).Hp;
                int hp1Before = refl.ReadWaypoint(convoy, 1).Hp;

                var (proj1, probe1) = ConvoyCol_SpawnProbe(
                    farPos, damage: 50, penetrate: 1,
                    mode: ConvoyCollisionProbeProj.ModeCustomTrue,
                    targetPoint: node0Center,
                    expectedTargetRect: node0Rect,
                    ownerHitCheck: false);

                bool aabbMissed = proj1 != null && !proj1.Hitbox.Intersects(node0Rect);
                yield return 1;

                int hp0After = refl.ReadWaypoint(convoy, 0).Hp;
                int hp1After = refl.ReadWaypoint(convoy, 1).Hp;
                bool customTruePass = proj1 != null
                    && probe1 != null
                    && aabbMissed
                    && probe1.CollidingCalls > 0
                    && probe1.SawExpectedTargetRect
                    && probe1.CollidingTrueReturns > 0
                    && hp0After == hp0Before - 50
                    && hp1After == hp1Before
                    && !proj1.active;

                Checkpoint("convoy_col_custom_true", customTruePass,
                    $"AabbMissed={aabbMissed} Calls={probe1?.CollidingCalls ?? 0} TrueRet={probe1?.CollidingTrueReturns ?? 0} Node0={hp0Before}->{hp0After} Node1={hp1Before}->{hp1After} KilledOnPen1={proj1 != null && !proj1.active}");
                ConvoyCol_ClearProbeProjectiles();

                // ----- Case 2: Custom Colliding => false while physical AABB intersects -----
                refl.ResetAllLivingNodesToFull(convoy);
                refl.ResetBioNodeTracking(convoy);
                Move(clearFeet);

                hp0Before = refl.ReadWaypoint(convoy, 0).Hp;
                var (proj2, probe2) = ConvoyCol_SpawnProbe(
                    node0Center, damage: 50, penetrate: 1,
                    mode: ConvoyCollisionProbeProj.ModeCustomFalse,
                    targetPoint: node0Center,
                    expectedTargetRect: node0Rect,
                    ownerHitCheck: false);

                bool aabbOverlapped = proj2 != null && proj2.Hitbox.Intersects(node0Rect);
                yield return 1;
                Move(clearFeet);
                yield return 1;

                hp0After = refl.ReadWaypoint(convoy, 0).Hp;
                bool customFalsePass = proj2 != null
                    && probe2 != null
                    && aabbOverlapped
                    && probe2.CollidingCalls > 0
                    && probe2.SawExpectedTargetRect
                    && probe2.CollidingFalseReturns > 0
                    && hp0After == hp0Before
                    && proj2.active
                    && proj2.penetrate == 1;

                Checkpoint("convoy_col_custom_false", customFalsePass,
                    $"AabbOverlap={aabbOverlapped} Calls={probe2?.CollidingCalls ?? 0} FalseRet={probe2?.CollidingFalseReturns ?? 0} Node0={hp0Before}->{hp0After} StillActive={proj2?.active ?? false} Pen={proj2?.penetrate ?? -99}");
                ConvoyCol_ClearProbeProjectiles();

                // ----- Case 3: Fall-through vanilla AABB when custom Colliding => null -----
                // Subcase 3a: Overlapping AABB -> hits Node 0 for exact damage & consumes penetrate
                refl.ResetAllLivingNodesToFull(convoy);
                refl.ResetBioNodeTracking(convoy);
                Move(clearFeet);

                hp0Before = refl.ReadWaypoint(convoy, 0).Hp;
                var (proj3a, probe3a) = ConvoyCol_SpawnProbe(
                    node0Center, damage: 45, penetrate: 1,
                    mode: ConvoyCollisionProbeProj.ModeFallbackNull,
                    targetPoint: node0Center,
                    expectedTargetRect: node0Rect,
                    ownerHitCheck: false);
                bool overlap3a = proj3a != null && proj3a.Hitbox.Intersects(node0Rect);
                yield return 1;

                int hp3aAfter = refl.ReadWaypoint(convoy, 0).Hp;
                bool vanillaHitOk = proj3a != null
                    && probe3a != null
                    && overlap3a
                    && probe3a.CollidingNullReturns > 0
                    && probe3a.SawExpectedTargetRect
                    && hp3aAfter == hp0Before - 45
                    && !proj3a.active;
                ConvoyCol_ClearProbeProjectiles();

                // Subcase 3b: Non-overlapping AABB -> misses Node 0 cleanly
                refl.ResetAllLivingNodesToFull(convoy);
                refl.ResetBioNodeTracking(convoy);
                Move(clearFeet);

                int hp3bBefore = refl.ReadWaypoint(convoy, 0).Hp;
                var (proj3b, probe3b) = ConvoyCol_SpawnProbe(
                    farPos, damage: 45, penetrate: 1,
                    mode: ConvoyCollisionProbeProj.ModeFallbackNull,
                    targetPoint: node0Center,
                    expectedTargetRect: node0Rect,
                    ownerHitCheck: false);
                bool miss3b = proj3b != null && !proj3b.Hitbox.Intersects(node0Rect);
                yield return 1;

                int hp3bAfter = refl.ReadWaypoint(convoy, 0).Hp;
                bool vanillaMissOk = proj3b != null
                    && probe3b != null
                    && miss3b
                    && probe3b.CollidingNullReturns > 0
                    && probe3b.SawExpectedTargetRect
                    && hp3bAfter == hp3bBefore
                    && proj3b.active;
                ConvoyCol_ClearProbeProjectiles();

                Checkpoint("convoy_col_vanilla_fallthrough", vanillaHitOk && vanillaMissOk,
                    $"HitOk={vanillaHitOk}({hp0Before}->{hp3aAfter},nullRet={probe3a?.CollidingNullReturns ?? 0}) MissOk={vanillaMissOk}({hp3bBefore}->{hp3bAfter},nullRet={probe3b?.CollidingNullReturns ?? 0})");

                // ----- Case 4: CanDamage() == false short-circuits before Colliding -----
                refl.ResetAllLivingNodesToFull(convoy);
                refl.ResetBioNodeTracking(convoy);
                Move(clearFeet);

                int hpCdBefore = refl.ReadWaypoint(convoy, 0).Hp;
                var (projCd, probeCd) = ConvoyCol_SpawnProbe(
                    node0Center, damage: 50, penetrate: 1,
                    mode: ConvoyCollisionProbeProj.ModeCustomTrue,
                    targetPoint: node0Center,
                    expectedTargetRect: node0Rect,
                    ownerHitCheck: false,
                    disableDamage: true);
                yield return 1;

                int hpCdAfter = refl.ReadWaypoint(convoy, 0).Hp;
                bool canDamageGuardOk = projCd != null
                    && probeCd != null
                    && probeCd.CollidingCalls == 0
                    && hpCdAfter == hpCdBefore
                    && projCd.active;
                Checkpoint("convoy_col_can_damage_false", canDamageGuardOk,
                    $"Calls={probeCd?.CollidingCalls ?? -1} Node0={hpCdBefore}->{hpCdAfter} Active={projCd?.active ?? false}");
                ConvoyCol_ClearProbeProjectiles();

                // ----- Case 5: Owner Gating (proj.ownerHitCheck + CanOwnerReachTarget) -----
                if (foundBlocked)
                {
                    refl.ResetAllLivingNodesToFull(convoy);
                    refl.ResetBioNodeTracking(convoy);
                    Move(blockedFeet);

                    bool prodBlockedLoS = !refl.CanOwnerReach(P, node0Rect);
                    int hpOwn0 = refl.ReadWaypoint(convoy, 0).Hp;

                    // 5a: ownerHitCheck = true from blocked LoS must NOT hit (even with custom Colliding => true).
                    var (projGated, probeGated) = ConvoyCol_SpawnProbe(
                        farPos, damage: 40, penetrate: 1,
                        mode: ConvoyCollisionProbeProj.ModeCustomTrue,
                        targetPoint: node0Center,
                        expectedTargetRect: node0Rect,
                        ownerHitCheck: true);
                    yield return 1;

                    int hpOwnAfterBlockedGated = refl.ReadWaypoint(convoy, 0).Hp;
                    bool gatedBlockedOk = prodBlockedLoS
                        && projGated != null
                        && probeGated != null
                        && probeGated.CollidingTrueReturns > 0
                        && hpOwnAfterBlockedGated == hpOwn0
                        && projGated.active;

                    // 5b: ownerHitCheck = false from the exact same blocked LoS MUST hit (proving ownerHitCheck is the gate).
                    Move(blockedFeet);
                    var (projUngated, _) = ConvoyCol_SpawnProbe(
                        farPos, damage: 35, penetrate: 1,
                        mode: ConvoyCollisionProbeProj.ModeCustomTrue,
                        targetPoint: node0Center,
                        expectedTargetRect: node0Rect,
                        ownerHitCheck: false);
                    yield return 1;

                    int hpOwnAfterUngated = refl.ReadWaypoint(convoy, 0).Hp;
                    bool ungatedHitOk = projUngated != null
                        && !projUngated.active
                        && hpOwnAfterUngated == hpOwn0 - 35
                        && projGated != null
                        && projGated.active;

                    // 5c: Move P to clear LoS -> the SAME still-active ownerHitCheck = true projectile now hits immediately!
                    Move(clearFeet);
                    bool prodClearLoS = refl.CanOwnerReach(P, node0Rect);
                    yield return 1;

                    int hpOwnAfterClear = refl.ReadWaypoint(convoy, 0).Hp;
                    bool gatedClearHitOk = prodClearLoS
                        && projGated != null
                        && !projGated.active
                        && hpOwnAfterClear == hpOwnAfterUngated - 40;

                    Checkpoint("convoy_col_owner_gating", gatedBlockedOk && ungatedHitOk && gatedClearHitOk,
                        $"BlockedLoS={prodBlockedLoS}(floor={blockedHasFloor}) GatedBlocked={gatedBlockedOk}({hpOwn0}->{hpOwnAfterBlockedGated}) UngatedHit={ungatedHitOk}({hpOwnAfterBlockedGated}->{hpOwnAfterUngated}) ClearLoS={prodClearLoS} GatedClearHit={gatedClearHitOk}({hpOwnAfterUngated}->{hpOwnAfterClear})");
                    ConvoyCol_ClearProbeProjectiles();
                }
                else
                {
                    Checkpoint("convoy_col_owner_gating", false,
                        $"Could not locate a non-solid blocked-LoS position within EngageRadius around Node0 {wp0.Pos} without modifying tiles.");
                }

                // ----- Case 6: Cooldowns — Local Immunity (timed + once-per-lifetime) -----
                refl.ResetAllLivingNodesToFull(convoy);
                refl.ResetBioNodeTracking(convoy);
                Move(clearFeet);

                int hpLoc0 = refl.ReadWaypoint(convoy, 0).Hp;
                var (projLoc, _) = ConvoyCol_SpawnProbe(
                    farPos, damage: 30, penetrate: -1,
                    mode: ConvoyCollisionProbeProj.ModeCustomTrue,
                    targetPoint: node0Center,
                    expectedTargetRect: node0Rect,
                    ownerHitCheck: false,
                    usesLocalImmunity: true,
                    localCooldown: 10,
                    timeLeft: 40);

                // Tick 0: Hit #1 (sets ReadyAt = T0 + 10)
                yield return 1;
                int hpLocHit1 = refl.ReadWaypoint(convoy, 0).Hp;
                bool locHit1Ok = hpLocHit1 == hpLoc0 - 30;

                // Ticks 1..9 (9 ticks): must stay blocked on every tick
                bool locBlockedAll9 = true;
                int locPrematureTick = -1;
                for (int k = 1; k < 10; k++)
                {
                    Move(clearFeet);
                    yield return 1;
                    if (refl.ReadWaypoint(convoy, 0).Hp != hpLocHit1)
                    {
                        locBlockedAll9 = false;
                        locPrematureTick = k;
                        break;
                    }
                }

                // Tick 10: cooldown expires -> Hit #2 (and infinite-penetrate probe stays active)
                Move(clearFeet);
                yield return 1;
                int hpLocHit2 = refl.ReadWaypoint(convoy, 0).Hp;
                bool locHit2Ok = locBlockedAll9 && hpLocHit2 == hpLocHit1 - 30 && projLoc != null && projLoc.active;
                ConvoyCol_ClearProbeProjectiles();

                // Subcase 6b: localNPCHitCooldown = -1 -> hits once, then never again for 15 ticks
                refl.ResetAllLivingNodesToFull(convoy);
                refl.ResetBioNodeTracking(convoy);
                Move(clearFeet);

                int hpOnce0 = refl.ReadWaypoint(convoy, 0).Hp;
                ConvoyCol_SpawnProbe(
                    farPos, damage: 30, penetrate: -1,
                    mode: ConvoyCollisionProbeProj.ModeCustomTrue,
                    targetPoint: node0Center,
                    expectedTargetRect: node0Rect,
                    ownerHitCheck: false,
                    usesLocalImmunity: true,
                    localCooldown: -1,
                    timeLeft: 40);

                yield return 1;
                int hpOnceHit1 = refl.ReadWaypoint(convoy, 0).Hp;
                bool onceHit1Ok = hpOnceHit1 == hpOnce0 - 30;
                bool onceStayedBlocked = true;
                for (int k = 0; k < 15; k++)
                {
                    Move(clearFeet);
                    yield return 1;
                    if (refl.ReadWaypoint(convoy, 0).Hp != hpOnceHit1)
                    {
                        onceStayedBlocked = false;
                        break;
                    }
                }
                ConvoyCol_ClearProbeProjectiles();

                Checkpoint("convoy_col_cooldown_local", locHit1Ok && locBlockedAll9 && locHit2Ok && onceHit1Ok && onceStayedBlocked,
                    $"Timed(cd=10):Hit1={locHit1Ok}({hpLoc0}->{hpLocHit1}) Blocked9={locBlockedAll9}(early={locPrematureTick}) Hit2={locHit2Ok}({hpLocHit1}->{hpLocHit2}); Once(cd=-1):Hit1={onceHit1Ok} Blocked15={onceStayedBlocked}");

                // ----- Case 7: Cooldowns — ID-Static (cross-projectile) & Global Piercing Gate -----
                // 7a: ID-Static gate shared across two distinct projectiles of the same type & owner
                refl.ResetAllLivingNodesToFull(convoy);
                refl.ResetBioNodeTracking(convoy);
                Move(clearFeet);

                int hpStat0 = refl.ReadWaypoint(convoy, 0).Hp;
                var (projStat1, _) = ConvoyCol_SpawnProbe(
                    farPos, damage: 25, penetrate: -1,
                    mode: ConvoyCollisionProbeProj.ModeCustomTrue,
                    targetPoint: node0Center,
                    expectedTargetRect: node0Rect,
                    ownerHitCheck: false,
                    usesIdStaticImmunity: true,
                    idStaticCooldown: 10,
                    timeLeft: 30);

                yield return 1; // Tick 0: projStat1 hits -> sets _bioNodeIdStaticGate = T0 + 10
                int hpStatHit1 = refl.ReadWaypoint(convoy, 0).Hp;
                bool statHit1Ok = hpStatHit1 == hpStat0 - 25;
                if (projStat1 != null) projStat1.active = false;

                // Spawn a brand-new projectile of the same type & owner
                ConvoyCol_SpawnProbe(
                    farPos, damage: 25, penetrate: -1,
                    mode: ConvoyCollisionProbeProj.ModeCustomTrue,
                    targetPoint: node0Center,
                    expectedTargetRect: node0Rect,
                    ownerHitCheck: false,
                    usesIdStaticImmunity: true,
                    idStaticCooldown: 10,
                    timeLeft: 30);

                bool statBlockedAll9 = true;
                for (int k = 1; k < 10; k++)
                {
                    Move(clearFeet);
                    yield return 1;
                    if (refl.ReadWaypoint(convoy, 0).Hp != hpStatHit1)
                    {
                        statBlockedAll9 = false;
                        break;
                    }
                }

                Move(clearFeet);
                yield return 1; // Tick 10: ID-static gate expires -> projStat2 hits
                int hpStatHit2 = refl.ReadWaypoint(convoy, 0).Hp;
                bool statHit2Ok = statBlockedAll9 && hpStatHit2 == hpStatHit1 - 25;
                ConvoyCol_ClearProbeProjectiles();

                // 7b: Global piercing gate (!usesLocal && !usesStatic && penetrate == -1 -> 12-tick cooldown)
                refl.ResetAllLivingNodesToFull(convoy);
                refl.ResetBioNodeTracking(convoy);
                Move(clearFeet);

                int hpGlob0 = refl.ReadWaypoint(convoy, 0).Hp;
                ConvoyCol_SpawnProbe(
                    farPos, damage: 25, penetrate: -1,
                    mode: ConvoyCollisionProbeProj.ModeCustomTrue,
                    targetPoint: node0Center,
                    expectedTargetRect: node0Rect,
                    ownerHitCheck: false,
                    timeLeft: 40);

                yield return 1; // Tick 0: hit #1 -> ReadyAt = T0 + 12, globalGate = T0 + 12
                int hpGlobHit1 = refl.ReadWaypoint(convoy, 0).Hp;
                bool globHit1Ok = hpGlobHit1 == hpGlob0 - 25;
                bool globBlockedAll11 = true;
                for (int k = 1; k < 12; k++)
                {
                    Move(clearFeet);
                    yield return 1;
                    if (refl.ReadWaypoint(convoy, 0).Hp != hpGlobHit1)
                    {
                        globBlockedAll11 = false;
                        break;
                    }
                }

                Move(clearFeet);
                yield return 1; // Tick 12: global gate expires -> hit #2
                int hpGlobHit2 = refl.ReadWaypoint(convoy, 0).Hp;
                bool globHit2Ok = globBlockedAll11 && hpGlobHit2 == hpGlobHit1 - 25;
                ConvoyCol_ClearProbeProjectiles();

                Checkpoint("convoy_col_cooldown_static_global",
                    statHit1Ok && statBlockedAll9 && statHit2Ok && globHit1Ok && globBlockedAll11 && globHit2Ok,
                    $"IdStatic(cd=10):Hit1={statHit1Ok} Blocked9={statBlockedAll9} Hit2={statHit2Ok}({hpStat0}->{hpStatHit1}->{hpStatHit2}); Global(cd=12):Hit1={globHit1Ok} Blocked11={globBlockedAll11} Hit2={globHit2Ok}({hpGlob0}->{hpGlobHit1}->{hpGlobHit2})");
            }

            // Withdraw from Stage 3 cleanly and restore StageProgress.
            if (convoy.IsBattle)
            {
                for (int i = 0; i < ConvoyCol_CmdThrottleWait; i++)
                    yield return 1;
                Conquest.Send(ConvoyCol_Channel, 5, 0);
            }
            for (int t = 0; t < 240 && convoy.Mode != ConvoyMode.None; t++)
                yield return 1;

            refl.SetProgress(convoy, origStageProgress);
            Checkpoint("convoy_col_stage3_cleanup",
                convoy.Mode == ConvoyMode.None && convoy.OpPhase == ConvoyStagePhase.Idle && !convoy.IsBattle && !Conquest.Busy && convoy.StageProgress == origStageProgress,
                $"Mode={convoy.Mode} Phase={convoy.OpPhase} Busy={Conquest.Busy} StageProgress={convoy.StageProgress}");

            // =================================================================
            // PART 2: Assisted Convoy Suppression & Practice Latch
            // =================================================================

            Vector2 anchor0 = ConvoyCol_SnapFloor(site0);
            Move(anchor0);
            for (int i = 0; i < ConvoyCol_CmdThrottleWait; i++)
                yield return 1;

            int ceramiteType = ModContent.ItemType<CeramiteBar>();
            int boltType = ModContent.ItemType<BoltRound>();
            int synapseType = ModContent.ItemType<HiveSynapse>();
            int fangType = ModContent.ItemType<TyrantFang>();
            int batonType = ModContent.ItemType<ConvoyVoxBaton>();

            // ----- Check 2A: Starting Convoy while debug assist is active must be rejected -----
            ToggleDebug("god");
            activeDebugToggle = "god";
            yield return 1;
            yield return 1;
            bool dirtyBeforeStart = !Conquest.Clean(P);

            Conquest.Send(ConvoyCol_Channel, 0, 0);
            yield return 1;
            yield return 1;
            yield return 1;
            bool startRejected = convoy.Mode == ConvoyMode.None && !convoy.IsBattle && !Conquest.Busy && convoy.StageProgress == origStageProgress;

            ToggleDebug("god");
            activeDebugToggle = null;
            yield return 1;
            yield return 1;
            bool cleanAfterGodOff = Conquest.Clean(P);

            Checkpoint("convoy_col_assisted_start_blocked", dirtyBeforeStart && startRejected && cleanAfterGodOff,
                $"DirtyWhileGod={dirtyBeforeStart} StartRejected={startRejected} CleanAfterOff={cleanAfterGodOff}");

            // ----- Check 2B: Enabling god / fly / lock mid-operation aborts Convoy cleanly -----
            bool allMidOpAbortsOk = true;
            var midOpDetails = new List<string>(3);

            foreach (string key in new[] { "god", "fly", "lock" })
            {
                Move(anchor0);
                for (int i = 0; i < ConvoyCol_CmdThrottleWait; i++)
                    yield return 1;

                int preCeramite = ConvoyCol_CountItemEverywhere(ceramiteType);
                int preBolt = ConvoyCol_CountItemEverywhere(boltType);
                bool preWon7 = Conquest.Won(ConvoyCol_VictoryBit);

                Conquest.Send(ConvoyCol_Channel, 0, 0);
                yield return 1;
                yield return 1;
                yield return 1;

                bool started = convoy.Mode == ConvoyMode.Operation && convoy.ActiveStage == 0 && convoy.IsBattle && Conquest.Clean(P);

                // For "god", wait through Briefing into Active so we prove Active-phase mid-op abort as well as Briefing abort.
                if (started && key == "god")
                {
                    for (int t = 0; t < 160 && convoy.Mode == ConvoyMode.Operation && convoy.OpPhase == ConvoyStagePhase.Briefing; t++)
                    {
                        Move(anchor0);
                        yield return 1;
                    }
                    started = convoy.Mode == ConvoyMode.Operation && convoy.OpPhase == ConvoyStagePhase.Active && convoy.IsBattle;
                }

                ToggleDebug(key);
                activeDebugToggle = key;
                yield return 1;
                yield return 1;

                bool abortedLost = convoy.OpPhase == ConvoyStagePhase.Lost
                    && !convoy.IsBattle
                    && refl.IsOperationTainted(convoy)
                    && !Conquest.Clean(P);
                bool noAdvanceOrReward = convoy.StageProgress == origStageProgress
                    && Conquest.Won(ConvoyCol_VictoryBit) == preWon7
                    && ConvoyCol_CountItemEverywhere(ceramiteType) == preCeramite
                    && ConvoyCol_CountItemEverywhere(boltType) == preBolt;

                ToggleDebug(key);
                activeDebugToggle = null;

                for (int t = 0; t < 240 && convoy.Mode != ConvoyMode.None; t++)
                    yield return 1;
                yield return 1;
                yield return 1;

                bool recoveredClean = convoy.Mode == ConvoyMode.None
                    && convoy.OpPhase == ConvoyStagePhase.Idle
                    && !Conquest.Busy
                    && Conquest.Clean(P)
                    && convoy.StageProgress == origStageProgress;

                bool keyOk = started && abortedLost && noAdvanceOrReward && recoveredClean;
                if (!keyOk) allMidOpAbortsOk = false;
                midOpDetails.Add($"{key}:start={started},abort={abortedLost},noCredit={noAdvanceOrReward},clean={recoveredClean}");
            }

            Checkpoint("convoy_col_assisted_mid_op_abort", allMidOpAbortsOk, string.Join(" | ", midOpDetails));

            // ----- Check 2C: Practice latch persistence + FinishOperation(won: true) defense-in-depth on Stage 3 -----
            Move(anchor3);
            for (int i = 0; i < ConvoyCol_CmdThrottleWait; i++)
                yield return 1;

            int preS3Ceramite = ConvoyCol_CountItemEverywhere(ceramiteType);
            int preS3Synapse = ConvoyCol_CountItemEverywhere(synapseType);
            int preS3Fang = ConvoyCol_CountItemEverywhere(fangType);
            int preS3Baton = ConvoyCol_CountItemEverywhere(batonType);
            bool preS3Won7 = Conquest.Won(ConvoyCol_VictoryBit);

            refl.SetProgress(convoy, 2);
            Conquest.Send(ConvoyCol_Channel, 0, 0);
            yield return 1;
            yield return 1;

            bool s3LatchStarted = convoy.Mode == ConvoyMode.Operation && convoy.ActiveStage == 2 && convoy.IsBattle;
            if (s3LatchStarted)
                refl.IsolateStage3ForNodeTests(convoy);

            // In a single tick BEFORE PostUpdateEverything runs:
            // 1. Enable /wh40k god.
            // 2. Run Conquest.UpdatePractice() so Conquest.Assisted latches true during the battle.
            // 3. Immediately turn /wh40k god BACK OFF.
            // 4. Verify Conquest.Assisted & !Conquest.Clean(P) STAY latched even after god mode is off!
            // 5. Invoke real ConvoySystem.FinishOperation(won: true) and prove defense-in-depth rejects victory, drops, and checkpoint!
            bool latchedAfterGodOff = false;
            bool finishBlockedToLost = false;
            bool s3NoCreditOrDrops = false;

            if (s3LatchStarted)
            {
                ToggleDebug("god");
                activeDebugToggle = "god";
                refl.RunUpdatePractice();
                ToggleDebug("god");
                activeDebugToggle = null;

                latchedAfterGodOff = refl.IsConquestAssisted() && !Conquest.Clean(P);
                refl.InvokeFinishOperation(convoy, won: true, announceDefault: true);

                finishBlockedToLost = convoy.OpPhase == ConvoyStagePhase.Lost
                    && !convoy.IsBattle
                    && refl.IsOperationTainted(convoy);
                s3NoCreditOrDrops = convoy.StageProgress == 2
                    && Conquest.Won(ConvoyCol_VictoryBit) == preS3Won7
                    && ConvoyCol_CountItemEverywhere(ceramiteType) == preS3Ceramite
                    && ConvoyCol_CountItemEverywhere(synapseType) == preS3Synapse
                    && ConvoyCol_CountItemEverywhere(fangType) == preS3Fang
                    && ConvoyCol_CountItemEverywhere(batonType) == preS3Baton;
            }

            for (int t = 0; t < 240 && convoy.Mode != ConvoyMode.None; t++)
                yield return 1;
            yield return 1;
            yield return 1;

            refl.SetProgress(convoy, origStageProgress);
            bool s3LatchRecovered = convoy.Mode == ConvoyMode.None
                && convoy.OpPhase == ConvoyStagePhase.Idle
                && !Conquest.Busy
                && !refl.IsConquestAssisted()
                && Conquest.Clean(P)
                && convoy.StageProgress == origStageProgress;

            Checkpoint("convoy_col_assisted_finish_latch",
                s3LatchStarted && latchedAfterGodOff && finishBlockedToLost && s3NoCreditOrDrops && s3LatchRecovered,
                $"Started={s3LatchStarted} LatchedAfterGodOff={latchedAfterGodOff} FinishBlockedToLost={finishBlockedToLost} NoCreditOrDrops={s3NoCreditOrDrops} RecoveredClean={s3LatchRecovered}");

            Log("convoy_collision_lab_done", new
            {
                tick = Tick,
                clean = Conquest.Clean(P),
                busy = Conquest.Busy,
                convoyMode = convoy.Mode.ToString(),
                stageProgress = convoy.StageProgress,
                wonBit7 = Conquest.Won(ConvoyCol_VictoryBit)
            });
        }
        finally
        {
            ConvoyCol_ClearProbeProjectiles();
            if (activeDebugToggle != null)
                ToggleDebug(activeDebugToggle);
            if (refl.Valid && convoy != null)
                refl.SetProgress(convoy, origStageProgress);
        }
    }

    // =========================================================================
    // Test-Local Helpers (Read-Only World Scans, Probe Spawning, Item Counting)
    // =========================================================================

    private (Projectile Proj, ConvoyCollisionProbeProj Probe) ConvoyCol_SpawnProbe(
        Vector2 center,
        int damage,
        int penetrate,
        int mode,
        Vector2 targetPoint,
        Rectangle expectedTargetRect,
        bool ownerHitCheck,
        bool usesLocalImmunity = false,
        int localCooldown = 0,
        bool usesIdStaticImmunity = false,
        int idStaticCooldown = 0,
        bool disableDamage = false,
        int timeLeft = 60)
    {
        int type = ModContent.ProjectileType<ConvoyCollisionProbeProj>();
        int idx = Projectile.NewProjectile(
            P.GetSource_Misc("atlas_convoy_collision"),
            center,
            Vector2.Zero,
            type,
            damage,
            0f,
            P.whoAmI,
            mode,
            targetPoint.X,
            targetPoint.Y);

        if ((uint)idx >= Main.maxProjectiles)
            return (null, null);

        Projectile proj = Main.projectile[idx];
        proj.Center = center;
        proj.velocity = Vector2.Zero;
        proj.penetrate = penetrate;
        proj.ownerHitCheck = ownerHitCheck;
        proj.usesLocalNPCImmunity = usesLocalImmunity;
        proj.localNPCHitCooldown = localCooldown;
        proj.usesIDStaticNPCImmunity = usesIdStaticImmunity;
        proj.idStaticNPCHitCooldown = idStaticCooldown;
        proj.localAI[0] = disableDamage ? 1f : 0f;
        proj.timeLeft = timeLeft;

        var probe = proj.ModProjectile as ConvoyCollisionProbeProj;
        if (probe != null)
            probe.ExpectedTargetRect = expectedTargetRect;

        return (proj, probe);
    }

    private static void ConvoyCol_ClearProbeProjectiles()
    {
        int type = ModContent.ProjectileType<ConvoyCollisionProbeProj>();
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.type == type)
                proj.active = false;
        }
    }

    private static Vector2 ConvoyCol_PickDisjointPos(ConvoySystem convoy, ConvoyCol_Reflection refl, Rectangle node0Rect)
    {
        int count = refl.WaypointCount(convoy);
        Rectangle[] allRects = new Rectangle[count];
        for (int i = 0; i < count; i++)
            allRects[i] = refl.ReadWaypoint(convoy, i).Hitbox;

        Vector2[] offsets =
        [
            new Vector2(220f, -110f),
            new Vector2(-220f, -110f),
            new Vector2(0f, -220f),
            new Vector2(260f, 96f),
            new Vector2(-260f, 96f)
        ];

        float minX = 40f * 16f;
        float maxX = (Main.maxTilesX - 40f) * 16f;
        float minY = 40f * 16f;
        float maxY = (Main.maxTilesY - 40f) * 16f;
        Vector2 center0 = node0Rect.Center.ToVector2();

        foreach (Vector2 off in offsets)
        {
            Vector2 cand = new(Math.Clamp(center0.X + off.X, minX, maxX), Math.Clamp(center0.Y + off.Y, minY, maxY));
            Rectangle probeBox = new((int)(cand.X - 8f), (int)(cand.Y - 8f), 16, 16);
            bool overlapsAny = false;
            for (int i = 0; i < count; i++)
            {
                if (probeBox.Intersects(allRects[i]))
                {
                    overlapsAny = true;
                    break;
                }
            }
            if (!overlapsAny)
                return cand;
        }

        return new Vector2(Math.Clamp(center0.X + 240f, minX, maxX), Math.Clamp(center0.Y - 120f, minY, maxY));
    }

    private static bool ConvoyCol_CanBoxHitRect(Vector2 playerTopLeft, int playerW, int playerH, Rectangle targetRect)
    {
        int insetX = Math.Min(4, targetRect.Width / 4);
        int insetY = Math.Min(4, targetRect.Height / 4);
        Vector2 targetPos = new(targetRect.X + insetX, targetRect.Y + insetY);
        int targetW = Math.Max(4, targetRect.Width - insetX * 2);
        int targetH = Math.Max(4, targetRect.Height - insetY * 2);
        return Collision.CanHit(playerTopLeft, playerW, playerH, targetPos, targetW, targetH);
    }

    private bool ConvoyCol_TryFindClearLoSFeet(Vector2 opAnchor, Vector2 nodePos, Rectangle nodeRect, out Vector2 result)
    {
        int pw = P.width;
        int ph = P.height;
        const float maxAnchorSq = 1450f * 1450f;

        // Pass 1: floor-supported spot near nodePos with clear line of sight.
        int[] dxs = [0, -48, 48, -96, 96, -144, 144, -192, 192];
        foreach (int dx in dxs)
        {
            if (!ConvoyCol_TryFindFloor(nodePos + new Vector2(dx, 0f), out Vector2 floor, pw, ph, riseTiles: 10, dropTiles: 14))
                continue;
            if (Vector2.DistanceSquared(floor, opAnchor) > maxAnchorSq)
                continue;
            Vector2 topLeft = new(floor.X - pw * 0.5f, floor.Y - ph);
            if (ConvoyCol_CanBoxHitRect(topLeft, pw, ph, nodeRect))
            {
                result = floor;
                return true;
            }
        }

        // Pass 2: open-air spot near nodePos with clear line of sight.
        for (int dy = -16; dy >= -160; dy -= 32)
        {
            foreach (int dx in dxs)
            {
                Vector2 feet = nodePos + new Vector2(dx, dy);
                if (Vector2.DistanceSquared(feet, opAnchor) > maxAnchorSq)
                    continue;
                int tx = (int)(feet.X / 16f);
                int ty = (int)(feet.Y / 16f);
                if (!WorldGen.InWorld(tx, ty, 28))
                    continue;
                Vector2 topLeft = new(feet.X - pw * 0.5f, feet.Y - ph);
                if (Collision.SolidCollision(topLeft, pw, ph) || Collision.LavaCollision(topLeft, pw, ph))
                    continue;
                if (ConvoyCol_CanBoxHitRect(topLeft, pw, ph, nodeRect)
                    && ConvoyCol_CanBoxHitRect(topLeft + new Vector2(0f, 6f), pw, ph, nodeRect))
                {
                    result = feet;
                    return true;
                }
            }
        }

        result = Vector2.Zero;
        return false;
    }

    private bool ConvoyCol_TryFindBlockedLoSFeet(
        Vector2 opAnchor, Vector2 nodePos, Rectangle nodeRect, out Vector2 result, out bool hasFloor)
    {
        int pw = P.width;
        int ph = P.height;
        const float maxAnchorSq = 1450f * 1450f;
        int baseTx = (int)(nodePos.X / 16f);
        int baseTy = (int)(nodePos.Y / 16f);

        // Pass 1: floor-supported position behind a wall/floor/hill (zero gravity drift during tick).
        for (int radius = 3; radius <= 42; radius += 2)
        {
            for (int dy = -24; dy <= 30; dy += 2)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    int tx = baseTx + side * radius;
                    int ty = baseTy + dy;
                    if (!WorldGen.InWorld(tx, ty, 28))
                        continue;

                    Tile floorTile = Main.tile[tx, ty];
                    if (!floorTile.HasUnactuatedTile)
                        continue;
                    if (!Main.tileSolid[floorTile.TileType] && !Main.tileSolidTop[floorTile.TileType])
                        continue;

                    Vector2 feet = new(tx * 16f + 8f, ty * 16f);
                    if (Vector2.DistanceSquared(feet, opAnchor) > maxAnchorSq)
                        continue;

                    Vector2 topLeft = new(feet.X - pw * 0.5f, feet.Y - ph);
                    if (Collision.SolidCollision(topLeft, pw, ph) || Collision.LavaCollision(topLeft, pw, ph))
                        continue;

                    if (!ConvoyCol_CanBoxHitRect(topLeft, pw, ph, nodeRect)
                        && !ConvoyCol_CanBoxHitRect(topLeft + new Vector2(0f, 4f), pw, ph, nodeRect))
                    {
                        result = feet;
                        hasFloor = true;
                        return true;
                    }
                }
            }
        }

        // Pass 2: open-air pocket (e.g. under a sky-island floor slab) where both start and post-gravity positions are blocked.
        for (int dy = 6; dy <= 34; dy += 2)
        {
            for (int dx = -30; dx <= 30; dx += 2)
            {
                int tx = baseTx + dx;
                int ty = baseTy + dy;
                if (!WorldGen.InWorld(tx, ty, 28))
                    continue;

                Vector2 feet = new(tx * 16f + 8f, ty * 16f);
                if (Vector2.DistanceSquared(feet, opAnchor) > maxAnchorSq)
                    continue;

                Vector2 topLeft = new(feet.X - pw * 0.5f, feet.Y - ph);
                Vector2 topLeftFall = topLeft + new Vector2(0f, 10f);
                if (Collision.SolidCollision(topLeft, pw, ph) || Collision.LavaCollision(topLeft, pw, ph))
                    continue;
                if (Collision.SolidCollision(topLeftFall, pw, ph) || Collision.LavaCollision(topLeftFall, pw, ph))
                    continue;

                if (!ConvoyCol_CanBoxHitRect(topLeft, pw, ph, nodeRect)
                    && !ConvoyCol_CanBoxHitRect(topLeftFall, pw, ph, nodeRect))
                {
                    result = feet;
                    hasFloor = false;
                    return true;
                }
            }
        }

        result = Vector2.Zero;
        hasFloor = false;
        return false;
    }

    private static Vector2 ConvoyCol_SnapFloor(Vector2 origin) =>
        ConvoyCol_TryFindFloor(origin, out Vector2 floor, 30, 52, 16, 20) ? floor : origin;

    private static bool ConvoyCol_TryFindFloor(
        Vector2 origin, out Vector2 floor, int width, int height, int riseTiles, int dropTiles)
    {
        floor = origin;
        if (origin == Vector2.Zero || !float.IsFinite(origin.X) || !float.IsFinite(origin.Y))
            return false;

        int tx = (int)(origin.X / 16f);
        int ty = (int)((origin.Y + 2f) / 16f);
        if (!WorldGen.InWorld(tx, ty, 24))
            return false;

        int maxDist = Math.Max(riseTiles, dropTiles);
        for (int d = 0; d <= maxDist; d++)
        {
            int tries = d == 0 ? 1 : 2;
            for (int side = 0; side < tries; side++)
            {
                bool up = side == 1;
                if (up && d > riseTiles) continue;
                if (!up && d > dropTiles) continue;

                int j = ty + (up ? -d : d);
                if (!WorldGen.InWorld(tx, j, 24)) continue;

                Tile tile = Main.tile[tx, j];
                if (!tile.HasUnactuatedTile) continue;
                if (!Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType]) continue;

                Vector2 feet = new(tx * 16f + 8f, j * 16f);
                Vector2 topLeft = feet - new Vector2(width * 0.5f, height);
                if (Collision.SolidCollision(topLeft, width, height)) continue;
                if (Collision.LavaCollision(topLeft, width, height)) continue;

                floor = feet;
                return true;
            }
        }
        return false;
    }

    private int ConvoyCol_CountItemEverywhere(int itemType)
    {
        int total = 0;
        for (int i = 0; i < P.inventory.Length; i++)
        {
            Item it = P.inventory[i];
            if (it != null && !it.IsAir && it.type == itemType)
                total += it.stack;
        }
        for (int i = 0; i < Main.maxItems; i++)
        {
            Item it = Main.item[i];
            if (it is { active: true } && it.type == itemType)
                total += it.stack;
        }
        return total;
    }
}
