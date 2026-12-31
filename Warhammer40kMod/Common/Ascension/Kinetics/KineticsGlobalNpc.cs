using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Chapters;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.NPCs.Bosses;
using Warhammer40kMod.Content.NPCs.Legions;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Purely visual GlobalNPC for Module Kinetics.
/// Upgrades all 17 regular enemies and 6 commanders with pose-aligned original pixel parts,
/// idle/attack anticipation tells, directional impact recoil, armor-break reactions,
/// boss phase silhouette changes, and species-distinct animated deaths.
/// Never alters AI, velocity, position, hitboxes, stats, loot, or chapter logic.
/// </summary>
public sealed class KineticsGlobalNpc : GlobalNPC
{
    public override bool InstancePerEntity => true;

    private KineticsUnit _unit;
    private bool _initialized;

    // Purely client-side visual state
    private int _prevLife;
    private int _prevFrameIndex;
    private int _prevAiState;
    private int _prevBossPhase;
    private Vector2 _prevVelocity;

    private float _anticipation;
    private float _actionPulse;
    private float _aimAngle;
    private int _hitTimer;
    private int _hitMax;
    private int _hitDir;
    private bool _hitCrit;

    private int _armorStage;
    private int _breakFlashTicks;
    private int _phaseFlashTicks;
    private int _reanimateTicks;

    // Classic Fighter visual trackers (read-only inference from frame/velocity/proximity)
    private int _bolterStanceTicks;
    private int _castCycleTicks;
    private int _treadCooldown;
    private bool _overlordRevived;

    public override bool AppliesToEntity(NPC entity, bool lateInstantiation)
        => KineticsCatalog.Resolve(entity.ModNPC) != KineticsUnit.None;

    private void EnsureInit(NPC npc)
    {
        if (_initialized) return;
        _initialized = true;
        _unit = KineticsCatalog.Resolve(npc.ModNPC);
        _prevLife = npc.life;
        _prevFrameIndex = FrameIndex(npc);
        _prevAiState = (int)npc.ai[0];
        _prevBossPhase = npc.ModNPC is Commander cmd ? cmd.Phase : 0;
        _prevVelocity = npc.velocity;
    }

    private static int FrameIndex(NPC npc) => npc.frame.Height > 0 ? npc.frame.Y / npc.frame.Height : 0;

    public override void PostAI(NPC npc)
    {
        if (Main.dedServ) return;
        EnsureInit(npc);
        if (_unit == KineticsUnit.None) return;

        ref readonly var spec = ref KineticsCatalog.Get(_unit);
        var fx = KineticsWorldFx.Current;

        if (_hitTimer > 0) _hitTimer--;
        if (_breakFlashTicks > 0) _breakFlashTicks--;
        if (_phaseFlashTicks > 0) _phaseFlashTicks--;
        if (_reanimateTicks > 0) _reanimateTicks--;
        if (_treadCooldown > 0) _treadCooldown--;

        _actionPulse = MathF.Max(0f, _actionPulse - 0.085f);

        int facing = npc.spriteDirection != 0 ? npc.spriteDirection : (npc.direction != 0 ? npc.direction : 1);
        int frameIdx = FrameIndex(npc);
        bool grounded = MathF.Abs(npc.velocity.Y) < 0.1f;

        // 1. Detect Necron Reanimation healing (NecronWarrior <30% regen & NecronOverlord Orb revive)
        if (spec.Species == KineticsSpecies.Necron && npc.life > _prevLife + 2)
        {
            bool bigRevive = spec.IsBoss && (npc.life - _prevLife) > npc.lifeMax * 0.15f;
            _reanimateTicks = Math.Max(_reanimateTicks, bigRevive ? 55 : 28);
            if (bigRevive)
            {
                _phaseFlashTicks = 26;
                fx?.SpawnPulse(KineticsPulseKind.ReanimateGrid, npc.Center, Vector2.Zero, 0f,
                    spec.BodyWidth * 0.7f * npc.scale, 4f, (sbyte)facing, spec.Palette.Accent, spec.Palette.AccentHot, 24);
            }
        }

        // 2. Footfall tread dust puffs on stride transitions for grounded heavy/clawed units
        if (spec.GroundedTreads && grounded && MathF.Abs(npc.velocity.X) > 1.35f && frameIdx != _prevFrameIndex && _treadCooldown <= 0)
        {
            if (frameIdx % 2 == 1)
            {
                fx?.SpawnTreadPuff(new Vector2(npc.Center.X, npc.Bottom.Y + npc.gfxOffY + 2f), facing, spec.Palette, npc.scale);
                _treadCooldown = spec.IsBoss ? 14 : 18;
            }
        }

        // 3. Archetype-specific anticipation, strike, shell ejection, and phase transition tracking
        if (npc.ModNPC is Commander boss)
            UpdateCommanderKinetics(npc, boss, in spec, facing, fx);
        else if (npc.ModNPC is LegionUnit)
            UpdateLegionUnitKinetics(npc, in spec, facing, fx);
        else
            UpdateClassicEnemyKinetics(npc, in spec, facing, frameIdx, grounded, fx);

        // 4. Sync armor-break thresholds defensively in case HP changed on client without local HitEffect
        UpdateArmorStage(npc, in spec, hitDir: -facing, spawnBurst: false);

        _prevLife = npc.life;
        _prevFrameIndex = frameIdx;
        _prevAiState = (int)npc.ai[0];
        _prevVelocity = npc.velocity;
    }

    private void UpdateCommanderKinetics(NPC npc, Commander boss, in KineticsSpec spec, int facing, KineticsWorldFx fx)
    {
        int step = (int)npc.ai[0];
        int phase = boss.Phase;

        if (phase > _prevBossPhase)
        {
            _phaseFlashTicks = 26;
            _breakFlashTicks = 20;
            _prevBossPhase = phase;
            fx?.SpawnArmorBreakBurst(npc.Center, in spec, -facing, npc.scale, stage: Math.Max(1, phase));
        }
        else if (phase < _prevBossPhase)
        {
            _prevBossPhase = phase;
        }

        // Step 1 = Telegraph, Step 2 = Strike, Step 4 = Transition
        if (boss.Preparing)
        {
            _anticipation = MathHelper.Lerp(_anticipation, Math.Clamp(boss.Charge, 0f, 1f), 0.35f);
            if (npc.HasValidTarget)
                _aimAngle = (Main.player[npc.target].Center - npc.Center).SafeNormalize(Vector2.UnitX * facing).ToRotation();
        }
        else if (step == 2) // Strike
        {
            if (_prevAiState == 1)
            {
                _actionPulse = 1f;
                // Compact boss lunge/cleave smear on melee commanders
                if (_unit is KineticsUnit.Bloodthirster or KineticsUnit.KeeperOfSecrets or KineticsUnit.HiveTyrant)
                {
                    fx?.SpawnPulse(KineticsPulseKind.MeleeSmear,
                        npc.Center + new Vector2(facing * 26f * npc.scale, -4f * npc.scale),
                        npc.velocity * 0.25f,
                        facing > 0 ? 0f : MathHelper.Pi,
                        30f * npc.scale,
                        6f,
                        (sbyte)facing,
                        spec.Palette.Accent,
                        spec.Palette.AccentHot,
                        12);
                }
            }
            _anticipation = MathF.Max(0f, _anticipation - 0.14f);
            if (npc.ModNPC is NecronOverlord overlord && overlord.Sweeping)
                _aimAngle += 0.025f * facing;
        }
        else
        {
            _anticipation = MathF.Max(0f, _anticipation - 0.08f);
        }
    }

    private void UpdateLegionUnitKinetics(NPC npc, in KineticsSpec spec, int facing, KineticsWorldFx fx)
    {
        int aiState = (int)npc.ai[0];
        int timer = (int)npc.ai[1];
        _aimAngle = npc.ai[2];

        if (aiState == 1) // Alert / Warning telegraph
        {
            float estWindup = _unit switch
            {
                KineticsUnit.PlagueMarine => 52f,
                KineticsUnit.NoiseMarine => 47f,
                KineticsUnit.Nurgling => 22f,
                KineticsUnit.Scarab => 26f,
                KineticsUnit.FlayedOne => 32f,
                KineticsUnit.TyranidWarrior => 33f,
                _ => 38f
            };
            _anticipation = Math.Clamp(timer / estWindup, 0.08f, 1f);
        }
        else if (aiState == 2) // Attacking / Strike
        {
            if (_prevAiState == 1)
            {
                _actionPulse = 1f;
                Vector2 aimDir = _aimAngle.ToRotationVector2();
                Vector2 muzzle = npc.Center + new Vector2(facing * npc.width * 0.48f, -2f);

                if (_unit is KineticsUnit.Berserker or KineticsUnit.TyranidWarrior or KineticsUnit.FlayedOne or KineticsUnit.Nurgling)
                {
                    fx?.SpawnPulse(KineticsPulseKind.MeleeSmear,
                        npc.Center + new Vector2(facing * 14f * npc.scale, -2f),
                        npc.velocity * 0.2f,
                        facing > 0 ? 0f : MathHelper.Pi,
                        18f * npc.scale,
                        4f,
                        (sbyte)facing,
                        spec.Palette.Accent,
                        spec.Palette.AccentHot,
                        10);
                }
                else if (_unit is KineticsUnit.PlagueMarine or KineticsUnit.RubricMarine or KineticsUnit.NoiseMarine or KineticsUnit.Termagant)
                {
                    fx?.SpawnPulse(KineticsPulseKind.MuzzlePip, muzzle, aimDir * 0.5f, _aimAngle,
                        12f * npc.scale, 4f, (sbyte)facing, spec.Palette.Accent, spec.Palette.AccentHot, 8);
                }
            }
            // NoiseMarine triple-burst cadence at Timer == 14 and 28
            if (_unit == KineticsUnit.NoiseMarine && timer is 14 or 28)
            {
                _actionPulse = 0.9f;
                Vector2 muzzle = npc.Center + new Vector2(facing * npc.width * 0.48f, -2f);
                fx?.SpawnPulse(KineticsPulseKind.MuzzlePip, muzzle, _aimAngle.ToRotationVector2() * 0.5f, _aimAngle,
                    12f * npc.scale, 4f, (sbyte)facing, spec.Palette.Accent, spec.Palette.AccentHot, 8);
            }
            _anticipation = MathF.Max(0f, _anticipation - 0.16f);
        }
        else
        {
            _anticipation = MathF.Max(0f, _anticipation - 0.08f);
        }
    }

    private void UpdateClassicEnemyKinetics(NPC npc, in KineticsSpec spec, int facing, int frameIdx, bool grounded, KineticsWorldFx fx)
    {
        Player target = npc.HasValidTarget ? Main.player[npc.target] : null;
        float dist = target is { active: true, dead: false } ? Vector2.Distance(npc.Center, target.Center) : 9999f;
        if (target is { active: true })
            _aimAngle = (target.Center - npc.Center).SafeNormalize(Vector2.UnitX * facing).ToRotation();

        switch (_unit)
        {
            case KineticsUnit.ChaosSpaceMarine:
            {
                // Frames 10..19 = raised bolter stance (_burstRemaining > 0 || _fireTimer >= 95)
                if (frameIdx >= 10)
                {
                    _bolterStanceTicks++;
                    if (_bolterStanceTicks <= 20)
                    {
                        _anticipation = Math.Clamp(_bolterStanceTicks / 20f, 0.15f, 1f);
                    }
                    else
                    {
                        _anticipation = 0.45f;
                        // 3-round burst fires every 12 ticks: eject hot brass shell casing + muzzle pip!
                        if ((_bolterStanceTicks - 21) % 12 == 0)
                        {
                            _actionPulse = 0.95f;
                            Vector2 breech = npc.Center + new Vector2(facing * 10f * npc.scale, -8f * npc.scale);
                            Vector2 muzzle = npc.Center + new Vector2(facing * 19f * npc.scale, -9f * npc.scale);
                            fx?.SpawnShellCasing(breech, facing, npc.scale);
                            fx?.SpawnPulse(KineticsPulseKind.MuzzlePip, muzzle, _aimAngle.ToRotationVector2() * 0.4f,
                                _aimAngle, 12f * npc.scale, 4f, (sbyte)facing, spec.Palette.Accent, spec.Palette.AccentHot, 7);
                        }
                    }
                }
                else
                {
                    _bolterStanceTicks = 0;
                    _anticipation = MathF.Max(0f, _anticipation - 0.10f);
                }
                break;
            }

            case KineticsUnit.KhorneBloodletter:
            case KineticsUnit.SlaaneshDaemonette:
            case KineticsUnit.TyranidHormagaunt:
            {
                // Detect exact leap burst (grounded -> sudden upward & horizontal launch)
                bool launched = MathF.Abs(_prevVelocity.Y) < 0.2f && npc.velocity.Y < -4.2f && MathF.Abs(npc.velocity.X) > 5.0f;
                if (launched)
                {
                    _actionPulse = 1f;
                    _anticipation = 0f;
                    fx?.SpawnTreadPuff(new Vector2(npc.Center.X, npc.Bottom.Y + npc.gfxOffY + 2f), facing, spec.Palette, npc.scale * 1.2f);
                    fx?.SpawnPulse(KineticsPulseKind.MeleeSmear,
                        npc.Center + new Vector2(facing * 14f * npc.scale, -2f),
                        npc.velocity * 0.25f,
                        facing > 0 ? -0.15f : MathHelper.Pi + 0.15f,
                        16f * npc.scale,
                        4f,
                        (sbyte)facing,
                        spec.Palette.Accent,
                        spec.Palette.AccentHot,
                        10);
                }
                else if (grounded && dist is > 55f and < 260f && MathF.Abs(npc.velocity.X) > 2.6f)
                {
                    _anticipation = MathF.Min(1f, _anticipation + 0.045f);
                }
                else
                {
                    _anticipation = MathF.Max(0f, _anticipation - 0.07f);
                }
                break;
            }

            case KineticsUnit.NurglePlaguebearer:
            {
                float want = dist < 170f ? Math.Clamp((170f - dist) / 110f, 0f, 1f) : 0f;
                _anticipation = MathHelper.Lerp(_anticipation, want, 0.1f);
                break;
            }

            case KineticsUnit.TzeentchPinkHorror:
            case KineticsUnit.TzeentchBlueHorror:
            {
                int cadence = _unit == KineticsUnit.TzeentchPinkHorror ? 105 : 130;
                float range = _unit == KineticsUnit.TzeentchPinkHorror ? 420f : 340f;
                if (dist < range)
                {
                    _castCycleTicks = (_castCycleTicks + 1) % cadence;
                    int windStart = cadence - 28;
                    _anticipation = _castCycleTicks >= windStart
                        ? (_castCycleTicks - windStart) / 28f
                        : MathF.Max(0f, _anticipation - 0.1f);
                    if (_castCycleTicks == 0) _actionPulse = 0.85f;
                }
                else
                {
                    _castCycleTicks = 0;
                    _anticipation = MathF.Max(0f, _anticipation - 0.08f);
                }
                break;
            }

            case KineticsUnit.NecronWarrior:
            {
                if (_reanimateTicks > 0)
                {
                    _anticipation = 0f;
                    break;
                }
                if (dist < 440f)
                {
                    _castCycleTicks = (_castCycleTicks + 1) % 95;
                    _anticipation = _castCycleTicks >= 68 ? (_castCycleTicks - 68) / 27f : MathF.Max(0f, _anticipation - 0.08f);
                    if (_castCycleTicks == 0)
                    {
                        _actionPulse = 0.9f;
                        fx?.SpawnPulse(KineticsPulseKind.MuzzlePip,
                            npc.Center + new Vector2(facing * 16f * npc.scale, -4f * npc.scale),
                            _aimAngle.ToRotationVector2() * 0.35f, _aimAngle, 12f * npc.scale, 2f,
                            (sbyte)facing, spec.Palette.Accent, spec.Palette.AccentHot, 8);
                    }
                }
                else
                {
                    _castCycleTicks = 0;
                    _anticipation = MathF.Max(0f, _anticipation - 0.08f);
                }
                break;
            }
        }
    }

    private void UpdateArmorStage(NPC npc, in KineticsSpec spec, int hitDir, bool spawnBurst)
    {
        if (npc.lifeMax <= 0) return;
        float hp = npc.life / (float)npc.lifeMax;
        int targetStage;
        if (spec.IsBoss)
            targetStage = hp <= 0.23f ? 3 : hp <= 0.58f ? 2 : hp <= 0.76f ? 1 : 0;
        else if (spec.HeavyArmor)
            targetStage = hp <= 0.30f ? 2 : hp <= 0.65f ? 1 : 0;
        else
            targetStage = hp <= 0.48f ? 1 : 0;

        if (targetStage > _armorStage)
        {
            _armorStage = targetStage;
            _breakFlashTicks = spec.IsBoss ? 18 : 12;
            if (spawnBurst)
                KineticsWorldFx.Current?.SpawnArmorBreakBurst(npc.Center, in spec, hitDir, npc.scale, targetStage);
        }
    }

    public override void HitEffect(NPC npc, NPC.HitInfo hit)
    {
        if (Main.dedServ) return;
        EnsureInit(npc);
        if (_unit == KineticsUnit.None) return;

        ref readonly var spec = ref KineticsCatalog.Get(_unit);
        var fx = KineticsWorldFx.Current;
        int dir = hit.HitDirection != 0 ? hit.HitDirection : (npc.direction != 0 ? -npc.direction : 1);

        if (npc.life <= 0)
        {
            // Respect NecronOverlord's CheckDead Orb revival: if an active ReanimationOrb exists for this boss,
            // it is reviving rather than dying!
            if (_unit == KineticsUnit.NecronOverlord && !_overlordRevived && HasActiveOrb(npc))
            {
                _overlordRevived = true;
                _reanimateTicks = 55;
                _phaseFlashTicks = 24;
                fx?.SpawnPulse(KineticsPulseKind.ReanimateGrid, npc.Center, Vector2.Zero, 0f,
                    spec.BodyWidth * 0.75f * npc.scale, 4f, (sbyte)dir, spec.Palette.Accent, spec.Palette.AccentHot, 24);
                return;
            }

            // Respect other modules' scripted boss defeat cutscenes (Scourge / Epitaph / Chapter)
            bool compactBoss = spec.IsBoss && (Conquest.NewBattle || IsChapterBoss(npc, out _));
            fx?.SpawnAnimatedDeath(npc, in spec, dir, compactBoss);
            return;
        }

        // Directional impact recoil & compact flank hit-spark
        bool heavy = hit.Crit || hit.Damage >= npc.lifeMax * 0.08f;
        _hitMax = heavy ? 13 : 9;
        _hitTimer = _hitMax;
        _hitDir = dir;
        _hitCrit = hit.Crit;

        Vector2 hitPos = npc.Center + new Vector2(-dir * spec.BodyWidth * 0.25f * npc.scale, Main.rand.NextFloat(-8f, 6f) * npc.scale);
        fx?.SpawnHitImpact(hitPos, in spec, dir, hit.Crit, npc.scale);

        UpdateArmorStage(npc, in spec, dir, spawnBurst: true);
    }

    private static bool HasActiveOrb(NPC overlord)
    {
        int masterTag = overlord.whoAmI + 1;
        foreach (var n in Main.ActiveNPCs)
        {
            if (n.ModNPC is ReanimationOrb && n.GetGlobalNPC<BattleOrigin>().Master == masterTag)
                return true;
        }
        return false;
    }

    private static bool IsChapterBoss(NPC npc, out bool breached)
    {
        breached = false;
        var cw = ChapterWorld.World;
        if (cw == null || !cw.Active || cw.Scene.BossIndex != npc.whoAmI || !cw.Ours(npc))
            return false;
        breached = cw.Scene.Breach > 0;
        return true;
    }

    private KineticsPose BuildPose(NPC npc, in KineticsSpec spec)
    {
        int facing = npc.spriteDirection != 0 ? npc.spriteDirection : (npc.direction != 0 ? npc.direction : 1);
        Vector2 foot = new(npc.Center.X, npc.Bottom.Y + npc.gfxOffY + 4f);
        float hitRecoil = _hitTimer > 0 && _hitMax > 0 ? (_hitTimer / (float)_hitMax) : 0f;

        int bossPhase = 0;
        int bossMove = 0;
        bool breached = false;
        if (npc.ModNPC is Commander cmd)
        {
            bossPhase = cmd.Phase;
            int seqLen = _unit switch
            {
                KineticsUnit.KeeperOfSecrets => 5,
                KineticsUnit.Bloodthirster or KineticsUnit.LordOfChange or KineticsUnit.HiveTyrant => 4,
                _ => 3
            };
            bossMove = Math.Abs((int)npc.ai[2]) % seqLen;
            IsChapterBoss(npc, out breached);
        }

        bool special = _unit switch
        {
            KineticsUnit.Berserker => npc.life < npc.lifeMax * 0.45f,
            KineticsUnit.RubricMarine => (int)npc.ai[0] == 2 && npc.ai[1] >= 19f,
            KineticsUnit.Termagant or KineticsUnit.TyranidHormagaunt => npc.TryGetGlobalNPC<Synapse>(out var syn) && syn.Active,
            _ => false
        };

        return new KineticsPose(
            Foot: foot,
            Facing: facing,
            Scale: npc.scale,
            Opacity: Math.Clamp(1f - npc.alpha / 255f, 0f, 1f),
            Time: Main.GameUpdateCount * 0.08f + npc.whoAmI * 1.37f,
            SpeedFrac: Math.Clamp(MathF.Abs(npc.velocity.X) / 5.5f, 0f, 1.35f),
            Airborne: MathF.Abs(npc.velocity.Y) > 0.35f,
            Anticipation: _anticipation,
            ActionPulse: _actionPulse,
            AimAngle: _aimAngle,
            HitRecoil: hitRecoil,
            HitDir: _hitDir,
            ArmorStage: _armorStage,
            BreakFlash: _breakFlashTicks > 0 ? _breakFlashTicks / 18f : 0f,
            BossPhase: bossPhase,
            BossMove: bossMove,
            PhaseFlash: _phaseFlashTicks > 0 ? _phaseFlashTicks / 26f : 0f,
            Breached: breached,
            SpecialFlag: special,
            ReanimateFrac: _reanimateTicks > 0 ? Math.Clamp(_reanimateTicks / 28f, 0f, 1f) : 0f);
    }

    public override void DrawEffects(NPC npc, ref Color drawColor)
    {
        if (Main.dedServ || npc.IsABestiaryIconDummy) return;
        EnsureInit(npc);
        if (_unit == KineticsUnit.None) return;

        ref readonly var spec = ref KineticsCatalog.Get(_unit);
        float flash = BattleEffects.Flash;

        if (_hitTimer > 0 && _hitMax > 0)
        {
            float k = (_hitTimer / (float)_hitMax) * (_hitCrit ? 0.42f : 0.24f) * flash;
            drawColor = Color.Lerp(drawColor, _hitCrit ? spec.Palette.AccentHot : Color.White, k);
        }
        else if (_reanimateTicks > 0)
        {
            drawColor = Color.Lerp(drawColor, spec.Palette.Accent, 0.26f * flash);
        }
        else if (_breakFlashTicks > 0 || _phaseFlashTicks > 0)
        {
            float k = Math.Max(_breakFlashTicks / 18f, _phaseFlashTicks / 26f) * 0.34f * flash;
            drawColor = Color.Lerp(drawColor, spec.Palette.AccentHot, k);
        }
    }

    public override bool PreDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || npc.IsABestiaryIconDummy) return true;
        EnsureInit(npc);
        if (_unit == KineticsUnit.None) return true;

        ref readonly var spec = ref KineticsCatalog.Get(_unit);
        var pose = BuildPose(npc, in spec);
        KineticsParts.DrawBack(spriteBatch, screenPos, drawColor, in spec, in pose);
        return true;
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || npc.IsABestiaryIconDummy) return;
        EnsureInit(npc);
        if (_unit == KineticsUnit.None) return;

        ref readonly var spec = ref KineticsCatalog.Get(_unit);
        var pose = BuildPose(npc, in spec);
        KineticsParts.DrawFront(spriteBatch, screenPos, drawColor, in spec, in pose);
    }
}
