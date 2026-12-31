using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.Trophies;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Original faceless crystal-space final avatar boss: Apex of Refraction.
/// High-speed teleporting mirror duelist with folded trajectory attacks, readable windups,
/// phase gates, anti-dogpile DPS smoothing, and staged defeat shatter.
/// </summary>
public sealed class RefractionAvatar : ModNPC
{
    private const int StepIntro = 0;
    private const int StepReposition = 1;
    private const int StepWindup = 2;
    private const int StepAct = 3;
    private const int StepTransition = 4;
    private const int StepDying = 5;

    public override string Texture => EncounterSprites.Prism;

    public ushort EncounterSerial { get; private set; }

    private int Step
    {
        get => (int)NPC.ai[0];
        set => NPC.ai[0] = value;
    }

    private int Tick
    {
        get => (int)NPC.ai[1];
        set => NPC.ai[1] = value;
    }

    private int Cycle
    {
        get => (int)NPC.ai[2];
        set => NPC.ai[2] = value;
    }

    private int Move => Cycle % 4;
    private bool Authority => Main.netMode != NetmodeID.MultiplayerClient;
    private Player Target => (uint)NPC.target < Main.maxPlayers ? Main.player[NPC.target] : Main.player[0];

    // Synced combat geometry
    private Vector2 _aimPoint;
    private Vector2 _blinkTruePos;
    private Vector2 _blinkMirrorPos;
    private Vector2 _dashPivot;
    private int _phaseMinTicks;
    private int _recentDamage;
    private int _recentDamageTimer;
    private int _dyingTick;
    private float _wingSpread = 0.6f;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = EncounterSprites.Count;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers { Scale = 0.38f, PortraitScale = .72f });
        NPCID.Sets.TrailCacheLength[Type] = 8;
        NPCID.Sets.TrailingMode[Type] = 0;
        NPCID.Sets.BossBestiaryPriority.Add(Type);
        NPCID.Sets.MPAllowedEnemies[Type] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = 76;
        NPC.height = 96;
        NPC.lifeMax = 64000;
        NPC.defense = 36;
        NPC.damage = 64;
        NPC.knockBackResist = 0f;
        NPC.value = 0f; // loot & progression handled authoritatively by RefractionSystem
        NPC.aiStyle = -1;
        NPC.boss = true;
        NPC.noGravity = true;
        NPC.noTileCollide = false;
        NPC.lavaImmune = true;
        NPC.netAlways = true;
        NPC.npcSlots = 12f;
        NPC.HitSound = SoundID.NPCHit5;
        NPC.DeathSound = SoundID.NPCDeath6;
        NPC.buffImmune[BuffID.Confused] = true;
        NPC.buffImmune[BuffID.OnFire] = true;
        NPC.buffImmune[BuffID.Frostburn] = true;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        // Endgame calibration balanced against Terminator Armor, VigilPrism & Seal weapons
        NPC.lifeMax = (int)(NPC.lifeMax * 0.74f * balance * bossAdjustment);
        NPC.damage = (int)(NPC.damage * 0.78f);
    }

    internal void InitializeEncounter(ushort serial, int partyCount)
    {
        EncounterSerial = serial;
        Step = StepIntro;
        Tick = 0;
        Cycle = 0;
        _phaseMinTicks = 0;

        // Classic multiplayer scaling (Expert/Master already scaled by ApplyDifficultyAndPlayerScaling)
        if (Main.netMode == NetmodeID.Server && !Main.expertMode && partyCount >= 2)
        {
            float factor = 1f + Math.Min(3, partyCount - 1) * 0.45f + Math.Clamp(partyCount - 4, 0, 4) * 0.15f;
            NPC.life = NPC.lifeMax = (int)Math.Round(NPC.lifeMax * factor);
        }
        NPC.netUpdate = true;
    }

    public override bool CheckActive() => false;

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(EncounterSerial);
        writer.Write(NPC.lifeMax);
        writer.Write(NPC.life);
        writer.Write(_aimPoint.X); writer.Write(_aimPoint.Y);
        writer.Write(_blinkTruePos.X); writer.Write(_blinkTruePos.Y);
        writer.Write(_blinkMirrorPos.X); writer.Write(_blinkMirrorPos.Y);
        writer.Write(_dashPivot.X); writer.Write(_dashPivot.Y);
        writer.Write((ushort)Math.Clamp(_dyingTick, 0, ushort.MaxValue));
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        EncounterSerial = reader.ReadUInt16();
        NPC.lifeMax = reader.ReadInt32();
        NPC.life = reader.ReadInt32();
        _aimPoint = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        _blinkTruePos = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        _blinkMirrorPos = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        _dashPivot = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        _dyingTick = reader.ReadUInt16();
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
    {
        cooldownSlot = ImmunityCooldownID.Bosses;
        // Contact damage only during active dash strike — never ambush on intro, transition, windup, or breach!
        var s = RefractionSystem.Current.State;
        if (!s.InCombat || s.TransitionTick > 0 || s.BreachTick > 0) return false;
        return Step == StepAct && Move == 2;
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        var s = RefractionSystem.Current.State;

        if (Step is StepIntro or StepDying)
        {
            modifiers.FinalDamage *= 0.05f;
            return;
        }

        if (s.TransitionTick > 0)
        {
            modifiers.FinalDamage *= 0.18f;
            return;
        }

        // A player must complete one orbital counter before the core breaks.
        // The remaining energy is visible on the phase HUD and is not reapplied.
        int floor=CurrentPhaseFloorLife();
        if (floor>1) modifiers.SetMaxDamage(Math.Max(1,NPC.life-floor));

        // Breach vulnerability rewards executing mirror / negative-space / sky-lance / relay mechanics!
        if (s.BreachTick > 0)
        {
            modifiers.FinalDamage *= 1.32f;
        }
        else if (s.Stage == RefractionStage.Phase4 && s.RelayCyclesCleared == 0)
        {
            // Each powered relay peels a layer off the ward.
            modifiers.FinalDamage *= 0.40f+0.14f*s.ChargedRelayCount;
        }

        // Smooth anti-dogpile DPS damper (protects readability in 4+ player endgame bursts without stalls)
        int budgetPerSec = Math.Max(900, (int)(NPC.lifeMax * 0.075f));
        if (_recentDamage > budgetPerSec)
        {
            float over = (_recentDamage - budgetPerSec) / (float)budgetPerSec;
            float damper = MathHelper.Clamp(1f / (1f + over * 0.9f), 0.35f, 1f);
            modifiers.FinalDamage *= damper;
        }
    }

    public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone) =>
        TrackDamageAndGate(damageDone);

    public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone) =>
        TrackDamageAndGate(damageDone);

    private void TrackDamageAndGate(int damageDone)
    {
        if (!Authority || damageDone <= 0) return;
        _recentDamage += damageDone;
        EnforcePhaseGates();
    }

    internal void ApplyRefractionShock(float fractionOfMaxLife)
    {
        if (!Authority || Step == StepDying) return;
        int dmg = Math.Max(150, (int)(NPC.lifeMax * fractionOfMaxLife));
        int floor = CurrentPhaseFloorLife();
        NPC.life = Math.Max(floor, NPC.life - dmg);
        CombatText.NewText(NPC.Hitbox, RefractionPalette.GoldBright, dmg, dramatic: true);
        EnforcePhaseGates();
        NPC.netUpdate = true;
    }

    private int CurrentPhaseFloorLife()
    {
        var stage = RefractionSystem.Current.State.Stage;
        return stage switch
        {
            RefractionStage.Phase1 => (int)(NPC.lifeMax * 0.75f),
            RefractionStage.Phase2 => (int)(NPC.lifeMax * 0.50f),
            RefractionStage.Phase3 => (int)(NPC.lifeMax * 0.25f),
            RefractionStage.Phase4 when RefractionSystem.Current.State.RelayCyclesCleared==0 => Math.Max(2,NPC.lifeMax/12),
            _ => 1
        };
    }

    private void EnforcePhaseGates()
    {
        var sys = RefractionSystem.Current;
        var s = sys.State;
        if (!s.InCombat || s.TransitionTick > 0 || Step == StepDying) return;

        float ratio = NPC.life / (float)Math.Max(1, NPC.lifeMax);
        const int minPhaseTicks = 420; // 7s minimum per phase so transitions never stack or blur

        if (s.Stage == RefractionStage.Phase1 && ratio <= 0.75f)
        {
            int gate = (int)(NPC.lifeMax * 0.75f);
            if (_phaseMinTicks < minPhaseTicks)
            {
                NPC.life = Math.Max(NPC.life, gate);
            }
            else
            {
                NPC.life = Math.Max(NPC.life, gate);
                AdvanceToPhase(RefractionStage.Phase2);
            }
        }
        else if (s.Stage == RefractionStage.Phase2 && ratio <= 0.50f)
        {
            int gate = (int)(NPC.lifeMax * 0.50f);
            if (_phaseMinTicks < minPhaseTicks)
            {
                NPC.life = Math.Max(NPC.life, gate);
            }
            else
            {
                NPC.life = Math.Max(NPC.life, gate);
                AdvanceToPhase(RefractionStage.Phase3);
            }
        }
        else if (s.Stage == RefractionStage.Phase3 && ratio <= 0.25f)
        {
            int gate = (int)(NPC.lifeMax * 0.25f);
            if (_phaseMinTicks < minPhaseTicks)
            {
                NPC.life = Math.Max(NPC.life, gate);
            }
            else
            {
                NPC.life = Math.Max(NPC.life, gate);
                AdvanceToPhase(RefractionStage.Phase4);
            }
        }
    }

    private void AdvanceToPhase(RefractionStage next)
    {
        _phaseMinTicks = 0;
        Step = StepTransition;
        Tick = 0;
        NPC.velocity *= 0.2f;
        RefractionSystem.Current.RequestPhaseAdvance(next);
        NPC.netUpdate = true;
    }

    public override bool CheckDead()
    {
        var s = RefractionSystem.Current.State;
        if (!s.Active || s.Serial != EncounterSerial)
            return true;

        // The first orbital counter is part of the final seal, even under burst damage.
        if (s.Stage != RefractionStage.Phase4 || s.RelayCyclesCleared==0)
        {
            NPC.life = Math.Max(1, CurrentPhaseFloorLife());
            EnforcePhaseGates();
            return false;
        }

        // Staged defeat shatter theatre (130 ticks)
        if (Step != StepDying)
        {
            NPC.life = 1;
            NPC.dontTakeDamage = true;
            NPC.velocity = Vector2.Zero;
            Step = StepDying;
            Tick = 0;
            _dyingTick = 1;
            RefractionSystem.ClearEncounterProjectiles(EncounterSerial);
            RefractionSystem.ClearEncounterNodes(EncounterSerial);
            if (Authority) NPC.netUpdate = true;
            return false;
        }

        return _dyingTick >= 130;
    }

    public override void AI()
    {
        var sys = RefractionSystem.Current;
        var s = sys.State;

        if (!s.Active || s.Serial != EncounterSerial || s.Ending)
        {
            if (Authority)
            {
                NPC.life = 0;
                NPC.active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
            }
            return;
        }

        NPC.timeLeft = 750;
        if (++_recentDamageTimer >= 60)
        {
            _recentDamageTimer = 0;
            _recentDamage = (int)(_recentDamage * 0.35f);
        }

        // Freeze safely if all players temporarily leave arena during withdrawal timer
        if (s.AwayTicks > 0)
        {
            NPC.velocity *= 0.85f;
            NPC.dontTakeDamage = true;
            return;
        }

        // Staged defeat animation
        if (Step == StepDying)
        {
            TickDying(s);
            return;
        }

        // Keep boss synced with phase transitions triggered by RefractionSystem
        if (s.TransitionTick > 0 && Step != StepTransition)
        {
            Step = StepTransition;
            Tick = 0;
            _phaseMinTicks = 0;
        }

        bool ward=s.Stage==RefractionStage.Phase4 && s.RelayCyclesCleared==0 && NPC.life<=CurrentPhaseFloorLife();
        if (Authority && ward) NPC.life=CurrentPhaseFloorLife();
        NPC.dontTakeDamage = Step == StepIntro || s.TransitionTick>0 || ward;
        if (s.InCombat && s.TransitionTick == 0)
        {
            _phaseMinTicks++;
            if (Authority) EnforcePhaseGates();
        }

        // Acquire nearest arena participant
        Player target = sys.NearestParticipant(NPC.Center, out _);
        if (target != null)
            NPC.target = target.whoAmI;
        else
            NPC.TargetClosest(false);

        Tick++;
        if (Target != null && Target.active)
            NPC.direction = NPC.spriteDirection = Target.Center.X >= NPC.Center.X ? 1 : -1;

        float desiredSpread = Step switch
        {
            StepWindup => 0.25f,
            StepAct => 1.15f,
            StepTransition => 1.35f,
            _ => s.BreachTick > 0 ? 0.15f : 0.72f
        };
        _wingSpread = MathHelper.Lerp(_wingSpread, desiredSpread, 0.14f);

        if (!Main.dedServ)
        {
            Color light = s.BreachTick > 0 ? RefractionPalette.GoldBright : RefractionPalette.CrystalBright;
            Lighting.AddLight(NPC.Center, light.ToVector3() * (0.72f * BattleEffects.Flash));
        }

        switch (Step)
        {
            case StepIntro:
                HoverToward(s.Anchor - new Vector2(0f, 200f), 8f);
                if (s.Stage != RefractionStage.Intro)
                    EnterStep(StepReposition);
                break;

            case StepTransition:
                HoverToward(s.Anchor - new Vector2(0f, 230f), 11f);
                if (s.TransitionTick <= 0)
                    EnterStep(StepReposition);
                break;

            case StepReposition:
                TickReposition(s);
                break;

            case StepWindup:
                TickWindup(s);
                break;

            case StepAct:
                TickAct(s);
                break;
        }
    }

    private void TickDying(in RefractionSnapshot s)
    {
        _dyingTick++;
        NPC.dontTakeDamage = true;
        HoverToward(s.Anchor - new Vector2(0f, 210f), 6f);
        _wingSpread = MathHelper.Lerp(_wingSpread, 1.55f, 0.05f);

        if (!Main.dedServ)
        {
            if (_dyingTick is 15 or 55 or 95)
            {
                BattleEffects.Play("Split", NPC.Center, 0.85f, -0.2f + _dyingTick * 0.004f);
                BattleEffects.Burst(NPC.Center, RefractionPalette.GoldBright, 18, 7f);
                BattleEffects.Kick(NPC.Center, 5f, 1500f);
            }
            if (_dyingTick == 128)
            {
                BattleEffects.Play("Victory", NPC.Center, 0.90f, 0.06f);
                BattleEffects.Burst(NPC.Center, RefractionPalette.CrystalCore, 36, 11f);
                BattleEffects.Kick(NPC.Center, 9f, 1800f);
            }
        }

        if (_dyingTick >= 130 && Authority)
        {
            RefractionSystem.Current.NotifyBossDefeated();
            NPC.life = 0;
            NPC.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
        }
    }

    private void TickReposition(in RefractionSnapshot s)
    {
        if (s.BreachTick > 0)
        {
            // Exposed during Breach: slow drift so melee and ranged builds alike can punish!
            NPC.velocity *= 0.88f;
            return;
        }

        if (Target == null || !Target.active) return;

        int phase = (int)s.Stage - (int)RefractionStage.Phase1; // 0..3
        float orbitSpeed = 0.022f + phase * 0.004f;
        float t = s.TotalTick * orbitSpeed;
        Vector2 flank = Target.Center + new Vector2(MathF.Cos(t) * 320f, -175f + MathF.Sin(t * 1.4f) * 65f);
        HoverToward(flank, 12.5f + phase * 1.2f);

        int restLen = Math.Max(22, (Main.expertMode ? 42 : 52) - phase * 6);
        if (Tick >= restLen && Authority)
        {
            PlanMove(s);
            EnterStep(StepWindup);
        }
    }

    private void PlanMove(in RefractionSnapshot s)
    {
        Vector2 p = Target.Center;
        _aimPoint = p + Target.velocity * 10f;

        if (Move == 0)
        {
            // Mirror-Blink Cross-Slash: pick left/right mirror flanks around target
            int side = Main.rand.NextBool() ? 1 : -1;
            _blinkTruePos = BossTerrain.Reachable(NPC, p + new Vector2(side * 285f, -72f));
            _blinkMirrorPos = BossTerrain.Reachable(NPC, p + new Vector2(-side * 285f, -72f));
        }
        else if (Move == 2)
        {
            // Z-Fold Dash: dash to a flanking crystal pivot, then fold straight through target
            int side = NPC.Center.X < p.X ? -1 : 1;
            _dashPivot = p + new Vector2(side * 260f, -150f);
            _aimPoint = p + new Vector2(-side * 220f, 20f);
        }
    }

    private int WindupLength(in RefractionSnapshot s)
    {
        int phase = (int)s.Stage - (int)RefractionStage.Phase1;
        int baseLen = Move switch
        {
            0 => 46, // Mirror-Blink telegraph
            1 => 40, // Folded Volley telegraph
            2 => 48, // Z-Fold Dash telegraph
            _ => 42  // Prism Ring telegraph
        };
        if (!Main.expertMode) baseLen += 8;
        return Math.Max(30, baseLen - phase * 3);
    }

    private int ActLength() => Move switch
    {
        0 => 48,
        1 => 44,
        2 => 58,
        _ => 64
    };

    private void TickWindup(in RefractionSnapshot s)
    {
        NPC.velocity *= 0.84f;
        int windup = WindupLength(s);

        if (Tick == 1 && !Main.dedServ)
            BattleEffects.Play(Move == 0 ? "Blink" : "Lock", NPC.Center, 0.56f, 0.15f);

        if (s.BreachTick > 0)
        {
            EnterStep(StepReposition);
            return;
        }

        if (Tick >= windup && Authority)
            EnterStep(StepAct);
    }

    private void TickAct(in RefractionSnapshot s)
    {
        if (s.BreachTick > 0)
        {
            EnterStep(StepReposition);
            return;
        }

        int phase = (int)s.Stage - (int)RefractionStage.Phase1;
        int projDmg = (Main.expertMode ? 42 : 34) + phase * 3;

        switch (Move)
        {
            case 0: // Mirror-Blink Cross-Slash
                if (Tick == 1)
                {
                    _blinkTruePos = BossTerrain.Reachable(NPC, _blinkTruePos);
                    _blinkMirrorPos = BossTerrain.Reachable(NPC, _blinkMirrorPos);
                    if (!Main.dedServ)
                    {
                        BattleEffects.Burst(NPC.Center, RefractionPalette.CrystalBright, 16, 6f);
                        BattleEffects.Play("Blink", _blinkTruePos, 0.72f, -0.14f);
                    }
                    NPC.Center = _blinkTruePos;
                    NPC.velocity = Vector2.Zero;
                    if (Authority) NPC.netUpdate = true;
                }
                if (Tick == 12 && Authority)
                {
                    Vector2 dirTrue = (Target.Center - _blinkTruePos).SafeNormalize(Vector2.UnitX);
                    FireSlash(_blinkTruePos, dirTrue * 12.5f, projDmg, isClone: false);
                    if (phase >= 2)
                    {
                        FireSlash(_blinkTruePos, dirTrue.RotatedBy(0.26f) * 11f, projDmg, isClone: false);
                        FireSlash(_blinkTruePos, dirTrue.RotatedBy(-0.26f) * 11f, projDmg, isClone: false);
                    }
                }
                // Mirror clone fires slightly staggered for readable weave cadence!
                if (Tick == (Main.expertMode ? 20 : 26) && Authority)
                {
                    Vector2 dirMirror = (Target.Center - _blinkMirrorPos).SafeNormalize(-Vector2.UnitX);
                    FireSlash(_blinkMirrorPos, dirMirror * 11.8f, projDmg, isClone: true);
                }
                break;

            case 1: // Folded Prism Volley
                NPC.velocity *= 0.90f;
                if (Tick == 6 && Authority)
                {
                    int count = (Main.expertMode ? 4 : 3) + (phase >= 2 ? 1 : 0);
                    Vector2 baseDir = (Target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
                    for (int i = 0; i < count; i++)
                    {
                        float frac = count == 1 ? 0f : (i / (float)(count - 1)) * 2f - 1f;
                        float outAngle = frac * 0.95f + (i % 2 == 0 ? 0.38f : -0.38f);
                        Vector2 launchDir = baseDir.RotatedBy(outAngle);
                        float legDist = 175f + MathF.Abs(frac) * 75f;
                        int foldTick = 22 + i * 3;
                        Vector2 vertex = NPC.Center + launchDir * legDist;
                        Vector2 postDir = (Target.Center - vertex).SafeNormalize(baseDir);
                        float postSpd = Main.expertMode ? 15.5f : 13.2f;
                        FireFoldedLance(NPC.Center, launchDir * (legDist / foldTick), vertex, postDir * postSpd, foldTick, projDmg);
                    }
                }
                break;

            case 2: // Z-Fold Dash (2-segment teleport/dash duelist)
                if (Tick == 1)
                {
                    if (!Main.dedServ)
                    {
                        BattleEffects.Play("Split", NPC.Center, 0.76f, 0.14f);
                        BattleEffects.Kick(NPC.Center, 4f, 1100f);
                    }
                }
                if (Tick <= 20)
                {
                    Vector2 seg1 = (_dashPivot - NPC.Center).SafeNormalize(Vector2.UnitX);
                    NPC.velocity = seg1 * 20f;
                    if (NPC.Center.DistanceSQ(_dashPivot) < 48f * 48f)
                        Tick = 20;
                }
                else if (Tick == 21)
                {
                    // Sharp 90-degree spatial fold at pivot!
                    if (Authority && Target != null && Target.active)
                    {
                        _aimPoint = Target.Center + Target.velocity * 8f;
                        Vector2 foldDir = (_aimPoint - NPC.Center).SafeNormalize(Vector2.UnitX);
                        FireSlash(NPC.Center, foldDir.RotatedBy(0.35f) * 10.5f, projDmg, isClone: true);
                        FireSlash(NPC.Center, foldDir.RotatedBy(-0.35f) * 10.5f, projDmg, isClone: true);
                        NPC.netUpdate = true;
                    }
                    if (!Main.dedServ)
                    {
                        BattleEffects.Play("Blink", NPC.Center, 0.72f, 0.28f);
                        BattleEffects.Burst(NPC.Center, RefractionPalette.GoldBright, 12, 5.5f);
                    }
                }
                else if (Tick <= 46)
                {
                    Vector2 seg2 = (_aimPoint - _dashPivot).SafeNormalize(Vector2.UnitX);
                    NPC.velocity = seg2 * (Main.expertMode ? 22f : 18.5f);
                }
                else
                {
                    NPC.velocity *= 0.84f;
                }
                break;

            default: // Prism Ring Convergence (Folded hexagon corona)
                HoverToward(s.Anchor - new Vector2(0f, 220f), 9f);
                if (Tick is 10 or 36 && Authority)
                {
                    int rays = Main.expertMode ? 6 : 5;
                    float offset = Tick * 0.04f;
                    for (int i = 0; i < rays; i++)
                    {
                        float a = offset + MathHelper.TwoPi * i / rays;
                        Vector2 outDir = a.ToRotationVector2();
                        Vector2 vertex = NPC.Center + outDir * 190f;
                        // Bend 75 degrees tangentially so the corona folds into a readable spiral gate!
                        Vector2 postDir = outDir.RotatedBy(Tick == 10 ? 1.25f : -1.25f);
                        FireFoldedLance(NPC.Center, outDir * (190f / 24f), vertex, postDir * (Main.expertMode ? 12.5f : 10.8f), 24, projDmg);
                    }
                }
                break;
        }

        if (Tick >= ActLength() && Authority)
        {
            Cycle++;
            NPC.velocity *= 0.35f;
            EnterStep(StepReposition);
        }
    }

    private void FireSlash(Vector2 from, Vector2 vel, int dmg, bool isClone)
    {
        int p = Projectile.NewProjectile(NPC.GetSource_FromAI(), from, vel,
            ModContent.ProjectileType<RefractionMirrorSlashProj>(), dmg, 1.5f, Main.myPlayer,
            EncounterSerial, isClone ? 1f : 0f, 0f);
        if ((uint)p < Main.maxProjectiles)
            Main.projectile[p].netUpdate = true;
    }

    private void FireFoldedLance(Vector2 from, Vector2 initVel, Vector2 vertex, Vector2 postVel, int foldTick, int dmg)
    {
        int p = Projectile.NewProjectile(NPC.GetSource_FromAI(), from, initVel,
            ModContent.ProjectileType<RefractionFoldedLanceProj>(), dmg, 1f, Main.myPlayer,
            EncounterSerial, foldTick, 0f);
        if ((uint)p < Main.maxProjectiles)
        {
            if (Main.projectile[p].ModProjectile is RefractionFoldedLanceProj lance)
                lance.SetFoldPlan(vertex, postVel);
            Main.projectile[p].netUpdate = true;
        }
    }

    private void EnterStep(int next)
    {
        Step = next;
        Tick = 0;
        if (Authority) NPC.netUpdate = true;
    }

    private void HoverToward(Vector2 dest, float speed)
    {
        Vector2 delta = dest - NPC.Center;
        float len = delta.Length();
        Vector2 desired = len > 4f ? (delta / len) * MathF.Min(speed, len * 0.09f) : Vector2.Zero;
        NPC.velocity = Vector2.Lerp(NPC.velocity, desired, 0.14f);
    }

    // =========================================================================
    // Custom 2x2 Pixel-Art Faceless Crystal Avatar Renderer (Zero Begin/End)
    // =========================================================================

    public override void FindFrame(int frameHeight)
    {
        int pose = Step switch
        {
            StepDying => 7,
            _ when !NPC.IsABestiaryIconDummy && RefractionSystem.Current.State.BreachTick > 0 => 5,
            StepIntro => Tick < 39 ? 2 : Tick < 87 ? 3 : EncounterSprites.Breathe(16),
            StepWindup => 2,
            StepAct when Move is 0 or 2 => 6,
            StepAct => 4,
            StepTransition => 3,
            _ => EncounterSprites.Breathe(16)
        };
        EncounterSprites.Set(NPC, frameHeight, pose);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (NPC.IsABestiaryIconDummy)
        {
            EncounterSprites.Draw(spriteBatch, NPC, NPC.Center - screenPos, 1, Color.White);
            return false;
        }

        var s = RefractionSystem.Current.State;
        float t = Main.GameUpdateCount * 0.04f;
        bool breached = s.BreachTick > 0;
        bool winding = Step == StepWindup;

        // 1. Readable Windup Telegraphs
        if (winding)
        {
            float frac = MathHelper.Clamp(Tick / (float)Math.Max(1, WindupLength(s)), 0f, 1f);
            DrawTelegraph(spriteBatch, frac);
        }

        // 2. Mirror Clone Silhouette during Mirror-Blink move
        if (Move == 0 && (Step == StepWindup || (Step == StepAct && Tick <= 32)))
        {
            float cloneAlpha = Step == StepWindup ? MathHelper.Clamp(Tick / 28f, 0f, 0.55f) : MathHelper.Clamp((32 - Tick) / 14f, 0f, 0.75f);
            DrawAvatarBody(spriteBatch, screenPos, _blinkMirrorPos, cloneAlpha, _wingSpread, t + 1.5f, isMirrorClone: true, breached: false);
        }

        // 3. Motion Afterimages during Z-Fold Dash
        if (Step == StepAct && Move == 2)
        {
            for (int i = NPC.oldPos.Length - 1; i >= 1; i -= 2)
            {
                if (NPC.oldPos[i] == Vector2.Zero) continue;
                float f = (1f - i / (float)NPC.oldPos.Length) * 0.34f;
                Vector2 ghost = NPC.oldPos[i] + NPC.Size * 0.5f;
                DrawAvatarBody(spriteBatch, screenPos, ghost, f, _wingSpread, t - i * 0.15f, isMirrorClone: true, breached: false);
            }
        }

        // 4. Main Faceless Crystal Avatar Body
        float fade = Step == StepIntro
            ? MathHelper.Clamp(Tick / 55f, 0.15f, 1f)
            : Step == StepDying
                ? MathHelper.Clamp(1f - (_dyingTick - 95f) / 35f, 0f, 1f)
                : 1f;

        Vector2 jitter = Step == StepDying && _dyingTick > 40
            ? new Vector2(MathF.Sin(_dyingTick * 1.9f), MathF.Cos(_dyingTick * 2.3f)) * (4f * (_dyingTick / 130f))
            : Vector2.Zero;

        DrawAvatarBody(spriteBatch, screenPos, NPC.Center + jitter, fade, _wingSpread, t, isMirrorClone: false, breached);

        // 5. Transition & Breach rings
        if (s.TransitionTick > 0)
        {
            float prog = 1f - s.TransitionTick / (float)RefractionSystem.TransitionDuration;
            RefractionDraw.WorldRing(spriteBatch, NPC.Center, 48f + prog * 170f,
                RefractionPalette.GoldBright * (1f - prog), 4f, 28);
        }

        if (breached)
        {
            float ratio = MathHelper.Clamp(s.BreachTick / 210f, 0f, 1f);
            RefractionDraw.WorldRing(spriteBatch, NPC.Center, 72f,
                RefractionPalette.GoldBright * 0.92f, 4f, 28, -MathHelper.PiOver2, MathHelper.TwoPi * ratio);
            RefractionDraw.WorldBracket(spriteBatch, NPC.Center, 54f, RefractionPalette.CrystalCore * 0.9f, t * 0.9f, 2f);
        }

        return false;
    }

    private void DrawTelegraph(SpriteBatch sb, float frac)
    {
        if (Move == 0)
        {
            // Mirror-Blink destinations: Gold diamond = TRUE arrival, Cyan ring = MIRROR reflection
            RefractionDraw.WorldDashedLine(sb, NPC.Center, _blinkTruePos, RefractionPalette.GoldBright * (0.45f + 0.45f * frac), 2f);
            RefractionDraw.WorldDashedLine(sb, NPC.Center, _blinkMirrorPos, RefractionPalette.CrystalBright * (0.35f + 0.35f * frac), 2f);

            float r = MathHelper.Lerp(52f, 18f, frac);
            RefractionDraw.WorldBracket(sb, _blinkTruePos, r, RefractionPalette.GoldBright * 0.92f, frac * 2.2f, 4f);
            RefractionDraw.WorldRing(sb, _blinkMirrorPos, r, RefractionPalette.CrystalBright * 0.78f, 2f, 16);
        }
        else if (Move == 2)
        {
            // Z-Fold Dash 2-leg preview
            Color col = frac > 0.65f ? RefractionPalette.HazardBright : RefractionPalette.GoldBright;
            RefractionDraw.WorldDashedLine(sb, NPC.Center, _dashPivot, col * 0.75f, 4f, 14f, 8f, -Tick * 2f);
            RefractionDraw.WorldDashedLine(sb, _dashPivot, _aimPoint, col * 0.90f, 4f, 14f, 8f, -Tick * 2.5f);
            RefractionDraw.WorldDiamond(sb, _dashPivot, 14f, 14f, RefractionPalette.Ink, RefractionPalette.GoldMid, RefractionPalette.GoldHot, frac * 2f);
        }
        else
        {
            // Folded Volley / Prism Ring gathering halo
            float r = MathHelper.Lerp(84f, 34f, frac);
            RefractionDraw.WorldRing(sb, NPC.Center, r, RefractionPalette.CrystalBright * (0.45f + 0.5f * frac), 4f, 20, frac * 1.6f);
        }
    }

    private void DrawAvatarBody(SpriteBatch sb, Vector2 screenPos, Vector2 center, float alpha, float wingSpread,
        float time, bool isMirrorClone, bool breached)
    {
        if (alpha <= .02f) return;
        // Keep the genuine avatar in gold and ivory. A cold, translucent reflection has
        // neither an emissive diamond nor the warm breach response.
        Color tone = isMirrorClone ? new Color(82, 184, 239) :
            breached ? new Color(255, 218, 162) : Color.White;
        float bob = Step == StepAct ? 0f : MathF.Sin(time * 2.2f) * 3f;
        float pulse = .16f + .09f * MathF.Sin(time * 2.8f);
        float charge = breached ? .96f : Step == StepWindup ? .69f :
            MathHelper.Clamp(pulse + MathF.Max(wingSpread - .65f, 0f) * .5f, 0f, .88f);
        int facing = NPC.direction;
        if (Step == StepAct && Move == 2 && MathF.Abs(NPC.velocity.X) > 1f)
            facing = Math.Sign(NPC.velocity.X);
        else if (Move == 0 && isMirrorClone && Target is { active: true } victim)
            facing = victim.Center.X >= center.X ? 1 : -1;
        EncounterSprites.Draw(sb, NPC, center - screenPos + new Vector2(0, bob),
            facing, tone, alpha, charge, breached ? RefractionPalette.GoldHot : RefractionPalette.CrystalCore,
            echo: isMirrorClone);
    }
}

/// <summary>
/// Interactive crystal geometry nodes across phases:
/// - FoldNode (Phase I): shatter to crack Avatar's Prism Ward (VigilPrism deals 2.2x bonus damage!)
/// - Keystone (Phase II): sits inside Negative Space cutout; shatter to invert puzzle &amp; stun Avatar
/// - Disruptor (Phase IV): dark-rose shard jamming an Allied Orbital Prism Pylon; shatter for +18% surge
/// </summary>
public sealed class RefractionPrismNodeNpc : ModNPC
{
    public override string Texture => "Warhammer40kMod/Content/NPCs/Bosses/MirrorShard";

    public ushort EncounterSerial => (ushort)NPC.ai[0];
    public RefractionNodeKind Kind => (RefractionNodeKind)(int)NPC.ai[1];
    private int RelaySlot => (int)NPC.ai[2];

    public override void SetDefaults()
    {
        NPC.width = 40;
        NPC.height = 44;
        NPC.lifeMax = 1150;
        NPC.defense = 10;
        NPC.damage = 0;
        NPC.knockBackResist = 0f;
        NPC.aiStyle = -1;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.lavaImmune = true;
        NPC.npcSlots = 0.25f;
        NPC.HitSound = SoundID.Item27;
        NPC.DeathSound = SoundID.Shatter;
    }

    internal void Configure(ushort serial, RefractionNodeKind kind, int relaySlot = 0)
    {
        NPC.ai[0] = serial;
        NPC.ai[1] = (float)kind;
        NPC.ai[2] = relaySlot;
        NPC.life = NPC.lifeMax = kind switch
        {
            RefractionNodeKind.Keystone => Main.expertMode ? 1250 : 900,
            RefractionNodeKind.Disruptor => Main.expertMode ? 1050 : 780,
            _ => Main.expertMode ? 1300 : 950
        };
        NPC.netUpdate = true;
    }

    public override bool CheckActive() => false;

    public override void ModifyHitByProjectile(Projectile projectile, ref NPC.HitModifiers modifiers)
    {
        // Reward Chapter A's VigilPrism trophy naturally without requiring it!
        if (projectile.ModProjectile is VigilBeamProj)
            modifiers.FinalDamage *= 2.2f;
    }

    public override void AI()
    {
        var sys = RefractionSystem.Current;
        var s = sys.State;

        if (!s.Active || s.Serial != EncounterSerial || s.Ending)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                NPC.life = 0;
                NPC.active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
            }
            return;
        }

        NPC.ai[3]++;
        float age = NPC.ai[3];

        if (Kind == RefractionNodeKind.Disruptor && s.Stage == RefractionStage.Phase4)
        {
            Vector2 pylon = s.GetRelayPos(RelaySlot);
            float orbitA = age * 0.045f + NPC.whoAmI;
            Vector2 desired = pylon + new Vector2(MathF.Cos(orbitA) * 62f, -44f + MathF.Sin(orbitA) * 26f);
            NPC.Center = Vector2.Lerp(NPC.Center, desired, 0.14f);
        }
        else
        {
            NPC.velocity = new Vector2(0f, MathF.Sin(age * 0.06f) * 0.45f);
        }

        // Expire FoldNodes cleanly after 11 seconds if ignored
        if (Kind == RefractionNodeKind.FoldNode && age > 660 && Main.netMode != NetmodeID.MultiplayerClient)
        {
            NPC.life = 0;
            NPC.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
            return;
        }

        if (!Main.dedServ)
        {
            Color glow = Kind switch
            {
                RefractionNodeKind.Keystone => RefractionPalette.NegMint,
                RefractionNodeKind.Disruptor => RefractionPalette.HazardBright,
                _ => RefractionPalette.CrystalBright
            };
            Lighting.AddLight(NPC.Center, glow.ToVector3() * (0.52f * BattleEffects.Flash));
        }
    }

    public override void OnKill()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        RefractionSystem.Current.NotifyNodeDestroyed(Kind, NPC.Center);
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.dedServ || NPC.life > 0) return;
        Color c = Kind switch
        {
            RefractionNodeKind.Keystone => RefractionPalette.NegMint,
            RefractionNodeKind.Disruptor => RefractionPalette.HazardBright,
            _ => RefractionPalette.GoldBright
        };
        BattleEffects.Burst(NPC.Center, c, 18, 6.5f);
        BattleEffects.Play("Split", NPC.Center, 0.65f, 0.25f);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ) return false;

        float t = Main.GameUpdateCount * 0.06f;
        var s = RefractionSystem.Current.State;

        Color mid, bright;
        if (Kind == RefractionNodeKind.Keystone)
        {
            mid = RefractionPalette.NegMint;
            bright = RefractionPalette.NegChalk;
        }
        else if (Kind == RefractionNodeKind.Disruptor)
        {
            mid = RefractionPalette.HazardMid;
            bright = RefractionPalette.HazardBright;
        }
        else
        {
            mid = RefractionPalette.CrystalMid;
            bright = RefractionPalette.GoldBright;
        }

        // Tether beam from Disruptor to its jammed pylon
        if (Kind == RefractionNodeKind.Disruptor && s.Stage == RefractionStage.Phase4)
        {
            Vector2 pylon = s.GetRelayPos(RelaySlot);
            RefractionDraw.WorldDashedLine(spriteBatch, NPC.Center, pylon, RefractionPalette.HazardBright * 0.85f, 4f, 10f, 6f, t * 18f);
        }

        // Crisp 2x2 pixel crystal silhouette
        float pulse = 1f + MathF.Sin(t * 2f) * 0.08f;
        RefractionDraw.WorldBracket(spriteBatch, NPC.Center, 26f * pulse, bright * 0.90f, t * 0.6f, 2f);
        RefractionDraw.WorldDiamond(spriteBatch, NPC.Center, 15f * pulse, 21f * pulse,
            RefractionPalette.Ink, mid, bright, Kind == RefractionNodeKind.Disruptor ? t * 0.5f : 0f);
        RefractionDraw.WorldBox(spriteBatch, NPC.Center, 6f, 6f, RefractionPalette.GoldHot);

        // Compact world HP bar right beneath node
        float hpRatio = MathHelper.Clamp(NPC.life / (float)Math.Max(1, NPC.lifeMax), 0f, 1f);
        if (hpRatio < 0.995f)
        {
            Vector2 barPos = NPC.Center + new Vector2(0f, 32f);
            RefractionDraw.WorldLine(spriteBatch, barPos - Vector2.UnitX * 20f, barPos + Vector2.UnitX * 20f, RefractionPalette.Ink, 6f);
            RefractionDraw.WorldLine(spriteBatch, barPos - Vector2.UnitX * 18f, barPos - Vector2.UnitX * 18f + Vector2.UnitX * (36f * hpRatio), bright, 2f);
        }

        return false;
    }
}
