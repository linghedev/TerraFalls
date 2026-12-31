using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Wholly original underground hive boss: Broodheart Matriarch (巢心母体).
/// Designed specifically for enclosed cavern combat inside Site(3):
/// - Staged 3-beat subterranean fissure intro (4.5s; 2.5s in Escalated mode).
/// - Large animated 2x2 pixel-art silhouette (horned crest, 3-tier chitin thorax, 4 articulated limbs, brood sac).
/// - 3 distinct phases (100%-65%, 65%-30%, <30%) with attacks directly reflecting active Incubators.
/// - Telegraphed Synaptic Overgrowth counterplay: breaking/cauterizing the siphoned incubator staggers the boss (+65% dmg).
/// - Distinct 2.5s authored death collapse before final shatter & reward payout.
/// </summary>
public sealed class BroodheartMatriarch : ModNPC
{
    public const int StepIntro = 0;
    public const int StepIdle = 1;
    public const int StepTelegraph = 2;
    public const int StepStrike = 3;
    public const int StepSiphon = 4;
    public const int StepExposed = 5;
    public const int StepTransition = 6;
    public const int StepDying = 7;

    private const int DeathDuration = 150;
    private const int ExposedDuration = 300;
    private const int SiphonDuration = 240;

    public override string Texture => EncounterSprites.Hive;

    private bool Authority => Main.netMode != NetmodeID.MultiplayerClient;
    internal int Step { get => (int)NPC.ai[0]; set => NPC.ai[0] = value; }
    internal int StepTick { get => (int)NPC.ai[1]; set => NPC.ai[1] = value; }
    internal int Cycle { get => (int)NPC.ai[2]; set => NPC.ai[2] = value; }
    internal int Phase { get => (int)NPC.ai[3]; set => NPC.ai[3] = value; }

    internal bool IsExposed => Step == StepExposed;
    internal bool IsSiphoning => Step == StepSiphon;
    internal bool IsDying => Step == StepDying;
    internal bool IsIntro => Step == StepIntro;
    internal int ExposedTicks => _exposedTicks;
    internal int SiphonNodeIndex => _siphonNode;

    private int CurrentMove => Phase == 0 ? (Cycle % 3) : (Cycle % 4);
    private float HealthFrac => NPC.lifeMax > 0 ? NPC.life / (float)NPC.lifeMax : 0f;
    private int RoundDamage => Phase >= 2 ? 32 : Phase == 1 ? 27 : 23;

    private Vector2 _aimPoint;
    private Vector2 _launchPoint;
    private int _siphonNode = -1;
    private int _exposedTicks;
    private int _windup = 54;
    private int _introLength = 270;
    private int _nodeRespawnCd;
    private bool _deathFinished;
    private bool _playedIntroClimax;
    private bool _lungeHit;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = EncounterSprites.Count;
        NPCID.Sets.BossBestiaryPriority.Add(Type);
        NPCID.Sets.NPCBestiaryDrawModifiers value = new() { Scale = 0.36f, PortraitScale = 0.66f };
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, value);
    }

    public override void SetDefaults()
    {
        NPC.width = 104;
        NPC.height = 116;
        NPC.lifeMax = 11800;
        NPC.defense = 18;
        NPC.damage = 52;
        NPC.knockBackResist = 0f;
        NPC.aiStyle = -1;
        NPC.boss = true;
        NPC.noGravity = true;
        NPC.noTileCollide = false;
        NPC.lavaImmune = true;
        NPC.netAlways = true;
        NPC.npcSlots = 10f;
        NPC.value = Item.buyPrice(gold: 8);
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath14;
        NPC.buffImmune[BuffID.Confused] = true;
        NPC.buffImmune[BuffID.Poisoned] = true;
        NPC.buffImmune[BuffID.Venom] = true;
        if (!Main.dedServ)
            Music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/Chitin");
    }

    public override void OnSpawn(IEntitySource source)
    {
        var sys = BroodheartSystem.Instance;
        _introLength = sys.Escalated ? 150 : 270;

        if (!Authority) return;
        float mult = sys.Escalated ? 1.25f : 1f;
        if (Main.netMode == NetmodeID.Server && !Main.expertMode)
        {
            int party = sys.CountNearbyPlayers();
            if (party > 1)
                mult *= 1f + Math.Min(3, party - 1) * 0.45f + Math.Clamp(party - 4, 0, 4) * 0.15f;
        }
        NPC.life = NPC.lifeMax = (int)MathF.Round(NPC.lifeMax * mult);
        NPC.netUpdate = true;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        NPC.lifeMax = (int)(NPC.lifeMax * 0.78f * balance * bossAdjustment);
        NPC.damage = (int)(NPC.damage * 0.84f);
    }

    public override bool CheckActive() => false;

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
    {
        cooldownSlot = ImmunityCooldownID.Bosses;
        if (Step is StepIntro or StepTransition or StepDying or StepExposed) return false;
        // During Burrow-Lunge windup, hold contact damage until actual lunge strike starts
        if (Step == StepTelegraph && CurrentMove == 2) return false;
        return true;
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (IsExposed)
            modifiers.FinalDamage *= 1.65f;
        else if (IsSiphoning)
            modifiers.FinalDamage *= 0.65f;
    }

    public override bool CheckDead()
    {
        if (_deathFinished) return true;
        if (Step == StepDying)
        {
            NPC.life = 1;
            return false;
        }

        // Intercept lethal damage to play the authored 2.5s defeat collapse safely
        NPC.life = 1;
        NPC.dontTakeDamage = true;
        NPC.velocity *= 0.2f;
        _siphonNode = -1;
        _exposedTicks = 0;
        Enter(StepDying);

        if (Authority)
            BroodheartSystem.Instance.BeginBossCollapse(NPC.Center);

        return false;
    }

    public override void OnKill()
    {
        if (Authority)
            BroodheartSystem.Instance.OnBossDefeated(NPC.Center);
    }

    public override void SendExtraAI(BinaryWriter w)
    {
        w.Write(NPC.lifeMax);
        w.Write(NPC.life);
        w.Write(_aimPoint.X);
        w.Write(_aimPoint.Y);
        w.Write(_launchPoint.X);
        w.Write(_launchPoint.Y);
        w.Write((short)_siphonNode);
        w.Write((short)_exposedTicks);
        w.Write((short)_windup);
        w.Write((short)_introLength);
    }

    public override void ReceiveExtraAI(BinaryReader r)
    {
        NPC.lifeMax = r.ReadInt32();
        NPC.life = r.ReadInt32();
        _aimPoint = new Vector2(r.ReadSingle(), r.ReadSingle());
        _launchPoint = new Vector2(r.ReadSingle(), r.ReadSingle());
        _siphonNode = r.ReadInt16();
        _exposedTicks = r.ReadInt16();
        _windup = r.ReadInt16();
        _introLength = r.ReadInt16();
    }

    private void Enter(int nextStep)
    {
        Step = nextStep;
        StepTick = 0;
        if (Authority) NPC.netUpdate = true;
    }

    /// <summary>
    /// Server/SP only: triggered when the player breaks or cauterizes the active Siphoned Incubator!
    /// Snaps the siphon tether back, staggers the boss for 5.0s (+65% damage), and purges 35% Hive Infection.
    /// </summary>
    internal void TriggerSynapticBacklash(Vector2 nodePos)
    {
        if (!Authority || IsDying || Step != StepSiphon) return;
        _siphonNode = -1;
        _exposedTicks = ExposedDuration;
        NPC.velocity *= 0.2f;
        Enter(StepExposed);

        var sys = BroodheartSystem.Instance;
        sys.AddInfection(-35);
        sys.BroadcastEventFx(nodePos, BroodheartSystem.FxBacklash);
        sys.SyncState();
    }

    public override void AI()
    {
        var sys = BroodheartSystem.Instance;
        if (!sys.Active || sys.Stage is BroodheartStage.Won or BroodheartStage.Lost)
        {
            if (Authority) BattleOrigin.Remove(NPC);
            return;
        }

        // Distinct authored 2.5s defeat collapse
        if (Step == StepDying)
        {
            RunDeathCollapse();
            return;
        }

        // Staged 3-beat intro inside the hive chamber
        if (Step == StepIntro)
        {
            RunStagedIntro(sys);
            return;
        }

        NPC.timeLeft = 750;
        NPC.dontTakeDamage = Step == StepTransition && StepTick < 32;

        // Target nearest active player inside the chamber
        Player target = sys.NearestPlayer(NPC.Center);
        if (target == null)
        {
            // Hover calmly at chamber center while withdrawal countdown runs in BroodheartSystem
            MoveTo(sys.Center - new Vector2(0f, 90f), 6f, 0.08f);
            return;
        }

        NPC.target = target.whoAmI;
        NPC.direction = NPC.spriteDirection = target.Center.X >= NPC.Center.X ? 1 : -1;

        // Check phase transitions (65% -> Phase 1, 30% -> Phase 2)
        if (Step != StepTransition && Step != StepExposed && Authority)
        {
            int wantedPhase = HealthFrac <= 0.30f ? 2 : HealthFrac <= 0.65f ? 1 : 0;
            if (wantedPhase > Phase)
            {
                Phase = wantedPhase;
                ReleaseSiphonMark();
                NPC.velocity *= 0.3f;
                Enter(StepTransition);
                sys.OnBossPhaseChanged(NPC, Phase);
                return;
            }
        }

        // Periodically replenish Boss-tethered Incubators up to phase cap (1 in P1, 2 in P2/P3)
        if (Authority && Step != StepExposed && Step != StepSiphon)
        {
            if (_nodeRespawnCd > 0) _nodeRespawnCd--;
            int cap = Phase == 0 ? 1 : 2;
            if (_nodeRespawnCd <= 0 && sys.CountBossNodes(NPC.whoAmI) < cap)
            {
                sys.SpawnBossIncubator(NPC);
                _nodeRespawnCd = Phase >= 2 ? 320 : 420;
            }
        }

        StepTick++;
        if (!Main.dedServ)
        {
            Color light = IsExposed ? BroodheartArt.AcidHot : BroodheartArt.SporeHot;
            Lighting.AddLight(NPC.Center, light.ToVector3() * (0.55f + Phase * 0.14f) * BattleEffects.Flash);
        }

        switch (Step)
        {
            case StepTransition:
                MoveTo(ClampInChamber(sys.Center - new Vector2(0f, 110f), sys.Center), 7f, 0.10f);
                if (StepTick == 1 && !Main.dedServ)
                {
                    BattleEffects.Play("Roar", NPC.Center, 0.82f, Phase >= 2 ? -0.22f : -0.06f);
                    BattleEffects.Kick(NPC.Center, 6.5f, 1300f);
                    BattleEffects.Burst(NPC.Center, BroodheartArt.AcidHot, 24, 8.5f);
                }
                if (StepTick >= 45 && Authority)
                {
                    // Immediately ensure full incubator complement for the new phase
                    int want = Phase == 0 ? 1 : 2;
                    while (sys.CountBossNodes(NPC.whoAmI) < want)
                        if (!sys.SpawnBossIncubator(NPC)) break;
                    Enter(StepIdle);
                }
                break;

            case StepExposed:
                NPC.velocity *= 0.88f;
                if (_exposedTicks > 0) _exposedTicks--;
                if (!Main.dedServ && StepTick % (BattleEffects.Reduced ? 18 : 10) == 0)
                    BattleEffects.Sparks(NPC.Center + Main.rand.NextVector2Circular(36f, 36f), DustID.CursedTorch, 2, 2.2f);
                if ((_exposedTicks <= 0 || StepTick >= ExposedDuration) && Authority)
                {
                    Cycle++;
                    Enter(StepIdle);
                }
                break;

            case StepSiphon:
                RunSynapticSiphon(sys, target);
                break;

            case StepTelegraph:
                NPC.velocity *= 0.82f;
                if (!Main.dedServ && StepTick == _windup - 10)
                    BattleEffects.Burst(NPC.Center, BroodheartArt.AcidHot, 12, 5.2f);
                if (StepTick >= _windup && Authority)
                {
                    _lungeHit = false;
                    Enter(StepStrike);
                }
                break;

            case StepStrike:
                RunStrike(sys, target);
                break;

            default: // StepIdle / Reposition inside enclosed chamber
                Vector2 desired = ClampInChamber(
                    new Vector2(
                        MathHelper.Lerp(sys.Center.X, target.Center.X, 0.42f) + (NPC.Center.X < target.Center.X ? -190f : 190f),
                        MathHelper.Lerp(sys.Center.Y, target.Center.Y, 0.45f) - 115f),
                    sys.Center);
                MoveTo(desired, Phase >= 2 ? 9.4f : 7.8f, 0.11f);
                int rest = Phase >= 2 ? 42 : Phase == 1 ? 56 : 72;
                if (sys.Escalated) rest = Math.Max(32, rest - 10);
                if (StepTick >= rest && Authority)
                    PrepareNextMove(sys, target);
                break;
        }
    }

    private void RunStagedIntro(BroodheartSystem sys)
    {
        NPC.dontTakeDamage = true;
        NPC.velocity = Vector2.Zero;
        NPC.Center = BossTerrain.Reachable(NPC, sys.Center - new Vector2(0f, 108f));
        StepTick++;

        float frac = StepTick / (float)Math.Max(1, _introLength);
        if (!Main.dedServ)
        {
            if (StepTick == 12)
            {
                BattleEffects.Play("Chitin", NPC.Center, 0.72f, -0.35f);
                BattleEffects.Kick(NPC.Center, 4.5f, 1400f);
            }
            if (StepTick == (int)(_introLength * 0.42f))
            {
                BattleEffects.Play("Overload", NPC.Center, 0.65f, -0.25f);
                BattleEffects.Kick(NPC.Center, 5.5f, 1400f);
            }
            if (!_playedIntroClimax && frac >= 0.74f)
            {
                _playedIntroClimax = true;
                BattleEffects.Play("Roar", NPC.Center, 0.88f, -0.18f);
                BattleEffects.Kick(NPC.Center, 8.5f, 1500f);
                BattleEffects.Burst(NPC.Center, BroodheartArt.SporeHot, 28, 9.5f);
                EngineEffects.SpawnShockwave(NPC.Center, 18f, 220f, BroodheartArt.SporeHot, BroodheartArt.AcidHot, 28, false);
            }
            if (StepTick % (BattleEffects.Reduced ? 16 : 8) == 0 && frac < 0.75f)
                BattleEffects.Sparks(NPC.Bottom, DustID.CursedTorch, 2, 4.2f, 1.1f, -Vector2.UnitY * 2.6f);
        }

        if (StepTick >= _introLength && Authority)
        {
            sys.EnterBossFight(NPC);
            Enter(StepIdle);
        }
    }

    private void RunDeathCollapse()
    {
        NPC.dontTakeDamage = true;
        NPC.velocity *= 0.86f;
        StepTick++;

        if (!Main.dedServ)
        {
            if (StepTick is 1 or 45 or 95)
            {
                BattleEffects.Play(StepTick == 1 ? "Overload" : "Burst", NPC.Center, 0.72f, -0.20f + StepTick * 0.002f);
                BattleEffects.Kick(NPC.Center, 4.5f + StepTick * 0.025f, 1450f);
                BattleEffects.Burst(NPC.Center + Main.rand.NextVector2Circular(44f, 44f),
                    StepTick == 95 ? BroodheartArt.AcidHot : BroodheartArt.SporeHot, 16, 7f);
            }
            if (StepTick % (BattleEffects.Reduced ? 14 : 6) == 0)
            {
                EngineEffects.SpawnDebris(NPC.Center + Main.rand.NextVector2Circular(40f, 40f), 2, 3f, 8f,
                    BroodheartArt.ChitinMid, BroodheartArt.AcidHot, -3.5f);
            }
            Lighting.AddLight(NPC.Center, BroodheartArt.AcidHot.ToVector3() * (0.6f + StepTick / (float)DeathDuration));
        }

        if (StepTick >= DeathDuration)
        {
            if (!Main.dedServ)
            {
                BattleEffects.Play("Victory", NPC.Center, 0.85f);
                BattleEffects.Kick(NPC.Center, 9.5f, 1650f);
                BattleEffects.Burst(NPC.Center, BroodheartArt.AcidHot, 36, 11f);
                EngineEffects.SpawnShockwave(NPC.Center, 22f, 260f, BroodheartArt.AcidHot, BroodheartArt.CoreWhite, 30, false);
            }
            if (Authority)
            {
                _deathFinished = true;
                NPC.life = 0;
                NPC.checkDead();
            }
        }
    }

    private void PrepareNextMove(BroodheartSystem sys, Player target)
    {
        int move = CurrentMove;
        _launchPoint = NPC.Center;

        // Move 3 (Phase 1+): Synaptic Overgrowth counterplay channel!
        if (move == 3)
        {
            int node = sys.EnsureSiphonNode(NPC);
            if (node >= 0)
            {
                _siphonNode = node;
                Enter(StepSiphon);
                if (!Main.dedServ) BattleEffects.Play("Alarm", NPC.Center, 0.65f, -0.18f);
                sys.SyncState();
                return;
            }
            // Fallback to Move 0 if no space for siphon node
            Cycle++;
            move = CurrentMove;
        }

        _aimPoint = move == 2
            ? ClampInChamber(target.Center + target.velocity * 10f, sys.Center)
            : target.Center;

        _windup = move switch
        {
            2 => Phase >= 2 ? 42 : 52,
            1 => Phase >= 2 ? 46 : 58,
            _ => Phase >= 2 ? 42 : 52
        };

        Enter(StepTelegraph);
        if (!Main.dedServ)
            BattleEffects.Play(move == 2 ? "Lock" : "Overload", NPC.Center, 0.56f, -0.12f);
    }

    private void RunStrike(BroodheartSystem sys, Player target)
    {
        int move = CurrentMove;
        int duration = move == 2 ? 44 : 48;

        switch (move)
        {
            case 0: // Incubator Spore Barrage (reflects live incubators!)
                if (StepTick == 1 && Authority)
                {
                    int liveNodes = sys.PulseBossIncubators(NPC.whoAmI, RoundDamage);
                    Vector2 aimDir = (_aimPoint - NPC.Center).SafeNormalize(Vector2.UnitX * NPC.direction);
                    int fan = Phase >= 2 ? 5 : (liveNodes > 0 ? 3 : 4);
                    HostileVolley.Fire(NPC, NPC.Center, aimDir * 7.6f, Payload.Spine, RoundDamage, fan, 0.24f);
                    if (liveNodes == 0)
                        _nodeRespawnCd = Math.Min(_nodeRespawnCd, 90);
                }
                if (StepTick == 1 && !Main.dedServ)
                    BattleEffects.Play("Spit", NPC.Center, 0.68f, -0.16f);
                break;

            case 1: // Bio-Tether Cross-Lash (corridors + cross-tether arcs between active incubators)
                if (StepTick is 1 or 16 or 30 && Authority)
                {
                    Vector2 aimDir = (_aimPoint - NPC.Center).SafeNormalize(Vector2.UnitX * NPC.direction);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector2 vel = aimDir.RotatedBy(s * 0.34f) * (Phase >= 2 ? 10.6f : 9.2f);
                        int id = Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center + vel * 3f, vel,
                            ModContent.ProjectileType<BroodheartLashProj>(), RoundDamage, 1f, Main.myPlayer, 0f);
                        if ((uint)id < Main.maxProjectiles) sys.TagProjectile(Main.projectile[id]);
                    }
                    if (StepTick == 16)
                        sys.FireIncubatorCrossLashes(NPC, RoundDamage);
                }
                if (StepTick is 1 or 16 && !Main.dedServ)
                    BattleEffects.Play("Chitin", NPC.Center, 0.62f, 0.08f);
                break;

            default: // Move 2: Enclosed-Space Burrow-Lunge + Drifting Spore Mines
                if (StepTick == 1 && !Main.dedServ)
                {
                    BattleEffects.Play("Rush", NPC.Center, 0.78f, -0.14f);
                    BattleEffects.Kick(NPC.Center, 4.5f, 1100f);
                }
                if (StepTick <= 28)
                {
                    Vector2 dir = (_aimPoint - _launchPoint).SafeNormalize(Vector2.UnitX * NPC.direction);
                    float spd = Phase >= 2 ? 15.5f : 13.0f;
                    Vector2 next = NPC.Center + dir * spd;
                    if (next.DistanceSQ(sys.Center) > 460f * 460f)
                        NPC.velocity *= 0.7f;
                    else
                        NPC.velocity = dir * spd;

                    if (Authority && !_lungeHit && StepTick is 8 or 16 or 24)
                    {
                        int id = Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center,
                            dir.RotatedBy(MathHelper.PiOver2 * (StepTick == 16 ? -1 : 1)) * 2.8f,
                            ModContent.ProjectileType<BroodheartSporeProj>(), RoundDamage, 1f, Main.myPlayer);
                        if ((uint)id < Main.maxProjectiles) sys.TagProjectile(Main.projectile[id]);
                    }
                }
                else
                {
                    NPC.velocity *= 0.84f;
                }
                break;
        }

        if (StepTick >= duration && Authority)
        {
            NPC.velocity *= 0.4f;
            Cycle++;
            Enter(StepIdle);
        }
    }

    private void RunSynapticSiphon(BroodheartSystem sys, Player target)
    {
        // Hover calmly near chamber apex so players have clean sightlines to the Siphoned Incubator
        MoveTo(ClampInChamber(sys.Center - new Vector2(0f, 145f), sys.Center), 6.2f, 0.10f);

        // Verify siphoned incubator is still alive
        bool nodeAlive = (uint)_siphonNode < Main.maxNPCs
            && Main.npc[_siphonNode] is { active: true, ModNPC: BroodheartIncubator inc } && inc.IsSiphoned;

        if (!nodeAlive)
        {
            if (Authority)
                TriggerSynapticBacklash(NPC.Center);
            return;
        }

        if (Authority && StepTick % 30 == 0)
            sys.AddInfection(4);

        // Channel completed without player counterplay: Hatch emergency brood surge + dodgeable radial corona
        if (StepTick >= SiphonDuration && Authority)
        {
            NPC nodeNpc = Main.npc[_siphonNode];
            ReleaseSiphonMark();
            sys.HatchFromIncubator(nodeNpc, emergencyBossSurge: true);

            int rays = Phase >= 2 ? 10 : 8;
            float baseAngle = (target.Center - NPC.Center).ToRotation();
            for (int i = 0; i < rays; i++)
            {
                Vector2 v = (baseAngle + MathHelper.TwoPi * i / rays).ToRotationVector2() * 6.4f;
                HostileVolley.Fire(NPC, NPC.Center, v, Payload.Spine, RoundDamage);
            }
            if (!Main.dedServ) BattleEffects.Play("Roar", NPC.Center, 0.78f, 0.12f);
            Cycle++;
            Enter(StepIdle);
        }
    }

    private void ReleaseSiphonMark()
    {
        if ((uint)_siphonNode < Main.maxNPCs && Main.npc[_siphonNode] is { active: true, ModNPC: BroodheartIncubator inc })
        {
            inc.Role = BroodheartIncubator.RoleBossNode;
            Main.npc[_siphonNode].netUpdate = true;
        }
        _siphonNode = -1;
    }

    private void MoveTo(Vector2 destination, float maxSpeed, float lerp)
    {
        Vector2 delta = destination - NPC.Center;
        float dist = delta.Length();
        Vector2 targetVel = dist < 4f ? Vector2.Zero : delta / dist * MathF.Min(maxSpeed, dist * 0.08f);
        NPC.velocity = Vector2.Lerp(NPC.velocity, targetVel, lerp);
    }

    private static Vector2 ClampInChamber(Vector2 point, Vector2 chamberCenter)
    {
        Vector2 rel = point - chamberCenter;
        rel.X = Math.Clamp(rel.X, -380f, 380f);
        rel.Y = Math.Clamp(rel.Y, -240f, 90f);
        return chamberCenter + rel;
    }

    public override void FindFrame(int frameHeight)
    {
        int pose = Step switch
        {
            StepIntro => StepTick < _introLength * .66f ? 2 : 3,
            StepTelegraph => 2,
            StepStrike => CurrentMove == 0 ? 4 : 3,
            StepSiphon => 5,
            StepExposed => StepTick < 12 ? 6 : 5,
            StepTransition => 3,
            StepDying => StepTick < DeathDuration / 3 ? 6 : 7,
            _ => EncounterSprites.Breathe(Phase >= 2 ? 12 : 20)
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
        float introFrac = Step == StepIntro ? StepTick / (float)Math.Max(1, _introLength) : 1f;
        float deathFrac = Step == StepDying ? StepTick / (float)DeathDuration : 0f;

        BroodheartArt.DrawMatriarch(
            spriteBatch, screenPos, NPC, drawColor,
            Step, StepTick, Phase, CurrentMove,
            IsExposed, _exposedTicks, introFrac, deathFrac,
            _aimPoint, _launchPoint, _windup);
        return false;
    }
}
