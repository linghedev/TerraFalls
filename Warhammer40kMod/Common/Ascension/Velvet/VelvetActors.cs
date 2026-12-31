using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Bestiary;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Original faceless violet sonic temple final avatar: The Faceless Cantor of the Velvet Nave.
/// Drives high-speed Executioner Trace combos, visual pulse-wave cadence, stave crescents,
/// anti-dogpile DPS dampening, hard phase-threshold clamping, and Phase IV Harmonic Aegis.
/// </summary>
public sealed class VelvetCantorNpc : ModNPC
{
    public override string Texture => EncounterSprites.Cantor;

    private const int StepIntro = 0;
    private const int StepReposition = 1;
    private const int StepWindup = 2;
    private const int StepAction = 3;
    private const int StepTransition = 4;
    private const int StepStagger = 5;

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

    private int MoveIndex
    {
        get => (int)NPC.ai[2];
        set => NPC.ai[2] = value;
    }

    private int ChainLeft
    {
        get => (int)NPC.ai[3];
        set => NPC.ai[3] = value;
    }

    internal Vector2 AimStart;
    internal Vector2 AimEnd;
    internal VelvetCantorPose Pose { get; private set; }
    internal float WindupRatio { get; private set; }
    internal bool ShowingTraceTelegraph => Step == StepWindup && MoveIndex == 0;
    internal bool ShowingTollTelegraph => Step == StepWindup && MoveIndex == 1;

    private float _recentDamage;
    private int _staggerDuration;
    private bool Authority => Main.netMode != NetmodeID.MultiplayerClient;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = EncounterSprites.Count;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers { Scale = 0.4f, PortraitScale = .72f });
        NPCID.Sets.TrailCacheLength[Type] = 8;
        NPCID.Sets.TrailingMode[Type] = 0;
        NPCID.Sets.BossBestiaryPriority.Add(Type);
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.Confused] = true;
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.Poisoned] = true;
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.OnFire] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = 64;
        NPC.height = 104;
        NPC.lifeMax = 96000;
        NPC.defense = 42;
        NPC.damage = 72;
        NPC.knockBackResist = 0f;
        NPC.value = Item.buyPrice(gold: 25);
        NPC.aiStyle = -1;
        NPC.boss = true;
        NPC.noGravity = true;
        NPC.noTileCollide = false;
        NPC.lavaImmune = true;
        NPC.netAlways = true;
        NPC.npcSlots = 12f;
        NPC.HitSound = null;
        NPC.DeathSound = null;
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry entry)
    {
        entry.Info.Add(BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Surface);
        entry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.Warhammer40kMod.Bestiary.VelvetCantorNpc"));
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        NPC.lifeMax = (int)(NPC.lifeMax * 0.82f * balance * bossAdjustment);
        NPC.damage = (int)(NPC.damage * 0.85f);
    }

    public override bool CheckActive() => false;

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
    {
        cooldownSlot = ImmunityCooldownID.Bosses;
        return Step is StepAction && MoveIndex == 0 && !NPC.dontTakeDamage;
    }

    private int CurrentPhaseLifeFloor()
    {
        var sys = VelvetSystem.Instance;
        return sys.Phase switch
        {
            VelvetPhase.Intro or VelvetPhase.Phase1 or VelvetPhase.ToPhase2 => (int)MathF.Ceiling(NPC.lifeMax * VelvetConst.Phase2Threshold),
            VelvetPhase.Phase2 or VelvetPhase.ToPhase3 => (int)MathF.Ceiling(NPC.lifeMax * VelvetConst.Phase3Threshold),
            VelvetPhase.Phase3 or VelvetPhase.ToPhase4 => (int)MathF.Ceiling(NPC.lifeMax * VelvetConst.Phase4Threshold),
            VelvetPhase.Phase4 when sys.AegisActive => (int)MathF.Ceiling(NPC.lifeMax * VelvetConst.SealedFloorRatio),
            _ => 0
        };
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        var sys = VelvetSystem.Instance;

        // Soft rolling DPS dampener so multi-player endgame dogpiles stay thrilling without skipping mechanics
        float capPerSec = NPC.lifeMax * (Main.expertMode ? 0.036f : 0.042f);
        if (_recentDamage > capPerSec)
        {
            float excess = _recentDamage / MathF.Max(1f, capPerSec);
            float scale = Math.Clamp(1f / (1f + (excess - 1f) * 1.15f), 0.30f, 1f);
            modifiers.FinalDamage *= scale;
        }

        if (sys.AegisActive)
            modifiers.FinalDamage *= 0.25f;
        else if (Step == StepStagger || sys.GrandStrikeFired)
            modifiers.FinalDamage *= 1.35f;

        int floor = CurrentPhaseLifeFloor();
        modifiers.ModifyHitInfo += (ref NPC.HitInfo info) =>
        {
            if (floor > 0 && NPC.life - info.Damage < floor)
                info.Damage = Math.Max(0, NPC.life - floor);
            _recentDamage += info.Damage;
        };
    }

    public override bool CheckDead()
    {
        int floor = CurrentPhaseLifeFloor();
        if (floor > 0)
        {
            NPC.life = Math.Max(1, floor);
            NPC.netUpdate = true;
            return false;
        }
        return true;
    }

    public override void OnKill()
    {
        if (Authority)
            VelvetSystem.Instance.NotifyBossDefeated(NPC.Center);
    }

    internal void BeginTransition(VelvetPhase nextTransition)
    {
        Step = StepTransition;
        Tick = 0;
        ChainLeft = 0;
        NPC.velocity *= 0.2f;
        if (Authority) NPC.netUpdate = true;
    }

    internal void EnterCombatPhase(VelvetPhase phase)
    {
        Step = StepReposition;
        Tick = 0;
        MoveIndex = 0;
        ChainLeft = 0;
        if (Authority) NPC.netUpdate = true;
    }

    internal void TriggerStagger(int durationTicks)
    {
        Step = StepStagger;
        Tick = 0;
        _staggerDuration = Math.Max(60, durationTicks);
        NPC.velocity *= 0.15f;
        if (Authority) NPC.netUpdate = true;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(NPC.lifeMax);
        writer.Write(NPC.life);
        writer.Write(AimStart.X); writer.Write(AimStart.Y);
        writer.Write(AimEnd.X); writer.Write(AimEnd.Y);
        writer.Write((short)_staggerDuration);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        NPC.lifeMax = reader.ReadInt32();
        NPC.life = reader.ReadInt32();
        AimStart = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        AimEnd = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        _staggerDuration = reader.ReadInt16();
    }

    public override void AI()
    {
        var sys = VelvetSystem.Instance;
        if (!sys.Active || sys.Ending)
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

        _recentDamage *= 0.982f;
        NPC.timeLeft = 750;

        if (!NPC.HasValidTarget || Main.player[NPC.target].DistanceSQ(sys.ArenaCenter) > VelvetConst.ArenaRadius * VelvetConst.ArenaRadius)
            NPC.TargetClosest(false);

        Player target = NPC.HasValidTarget ? Main.player[NPC.target] : null;
        Vector2 targetPos = target != null ? target.Center : sys.ArenaCenter - Vector2.UnitY * 60f;
        NPC.direction = NPC.spriteDirection = (targetPos.X >= NPC.Center.X) ? 1 : -1;

        if (!Main.dedServ)
        {
            float l = BattleEffects.Reduced ? 0.35f : 0.65f;
            Lighting.AddLight(NPC.Center, 0.72f * l, 0.32f * l, 0.95f * l);
        }

        // Handle Intro staging
        if (sys.Phase == VelvetPhase.Intro)
        {
            Step = StepIntro;
            Pose = VelvetCantorPose.Transition;
            WindupRatio = 0f;
            NPC.dontTakeDamage = true;
            Vector2 perch = sys.ArenaCenter - Vector2.UnitY * 185f;
            NPC.velocity = Vector2.Lerp(NPC.velocity, (perch - NPC.Center) * 0.09f, 0.16f);
            return;
        }

        // Handle Transition Theatre
        if (sys.Phase is VelvetPhase.ToPhase2 or VelvetPhase.ToPhase3 or VelvetPhase.ToPhase4)
        {
            Step = StepTransition;
            Pose = VelvetCantorPose.Transition;
            WindupRatio = 0f;
            NPC.dontTakeDamage = true;
            Vector2 apex = sys.ArenaCenter - Vector2.UnitY * (sys.Phase == VelvetPhase.ToPhase4 ? 260f : 230f);
            NPC.velocity = Vector2.Lerp(NPC.velocity, (apex - NPC.Center) * 0.08f, 0.14f);
            return;
        }

        NPC.dontTakeDamage = false;
        Tick++;

        int phaseNum = sys.Phase switch
        {
            VelvetPhase.Phase1 => 1,
            VelvetPhase.Phase2 => 2,
            VelvetPhase.Phase3 => 3,
            _ => 4
        };

        switch (Step)
        {
            case StepStagger:
                Pose = VelvetCantorPose.Staggered;
                WindupRatio = 0f;
                NPC.velocity *= 0.88f;
                if (Tick >= Math.Max(60, _staggerDuration))
                {
                    Step = StepReposition;
                    Tick = 0;
                    if (Authority) NPC.netUpdate = true;
                }
                break;

            case StepReposition:
            {
                Pose = VelvetCantorPose.Hover;
                WindupRatio = 0f;
                float side = NPC.Center.X < targetPos.X ? -1f : 1f;
                Vector2 orbit = targetPos + new Vector2(side * 320f, -150f + MathF.Sin(sys.TotalAge * 0.045f) * 42f);
                // Keep within arena bounds so the boss never drags the fight away from landmarks
                orbit.X = MathHelper.Clamp(orbit.X, sys.ArenaCenter.X - 540f, sys.ArenaCenter.X + 540f);
                orbit.Y = MathHelper.Clamp(orbit.Y, sys.ArenaCenter.Y - 420f, sys.ArenaCenter.Y - 70f);
                Vector2 delta = orbit - NPC.Center;
                float speed = phaseNum >= 3 ? 13.5f : 11f;
                NPC.velocity = Vector2.Lerp(NPC.velocity, delta.SafeNormalize(Vector2.Zero) * Math.Min(speed, delta.Length() * 0.09f), 0.14f);

                int restTicks = Main.expertMode ? Math.Max(26, 46 - phaseNum * 5) : Math.Max(34, 54 - phaseNum * 5);
                if (Tick >= restTicks)
                    BeginWindup(targetPos, phaseNum);
                break;
            }

            case StepWindup:
            {
                NPC.velocity *= 0.84f;
                int windupLen = MoveIndex switch
                {
                    0 => Main.expertMode ? 30 : 36, // Trace dash sightline
                    1 => Main.expertMode ? 38 : 44, // Visual pulse wave toll
                    _ => Main.expertMode ? 32 : 38  // Stave crescents
                };
                WindupRatio = MathHelper.Clamp(Tick / (float)windupLen, 0f, 1f);
                Pose = MoveIndex == 1 ? VelvetCantorPose.Toll : VelvetCantorPose.Windup;

                if (MoveIndex == 0 && Tick < windupLen - 10 && target != null)
                {
                    // Tracks gently during first part of windup, then locks strictly for fair dodge!
                    AimStart = NPC.Center;
                    Vector2 dir = (target.Center + target.velocity * 8f - AimStart).SafeNormalize(Vector2.UnitX * NPC.direction);
                    AimEnd = AimStart + dir * (phaseNum >= 3 ? 640f : 560f);
                }

                if (Tick >= windupLen)
                {
                    Step = StepAction;
                    Tick = 0;
                    if (Authority) NPC.netUpdate = true;
                }
                break;
            }

            case StepAction:
                ExecuteMove(targetPos, phaseNum);
                break;

            default:
                Step = StepReposition;
                Tick = 0;
                break;
        }
    }

    private void BeginWindup(Vector2 targetPos, int phaseNum)
    {
        Step = StepWindup;
        Tick = 0;
        AimStart = NPC.Center;
        Vector2 dir = (targetPos - AimStart).SafeNormalize(Vector2.UnitX * NPC.direction);
        AimEnd = AimStart + dir * (phaseNum >= 3 ? 640f : 560f);
        if (MoveIndex == 0 && ChainLeft <= 0)
            ChainLeft = phaseNum >= 3 ? 3 : 2;
        if (Authority) NPC.netUpdate = true;
    }

    private void ExecuteMove(Vector2 targetPos, int phaseNum)
    {
        var sys = VelvetSystem.Instance;

        if (MoveIndex == 0)
        {
            // High-speed Executioner Trace dash -> leaves luminous delayed snap-cut corridor!
            Pose = VelvetCantorPose.Dash;
            WindupRatio = 0f;
            const int dashTicks = 18;
            if (Tick <= dashTicks)
            {
                Vector2 seg = AimEnd - AimStart;
                Vector2 dir = seg.SafeNormalize(Vector2.UnitX * NPC.direction);
                float dashSpeed = seg.Length() / dashTicks;
                NPC.velocity = dir * dashSpeed;
                NPC.direction = NPC.spriteDirection = dir.X >= 0 ? 1 : -1;

                if (Tick == dashTicks && Authority)
                {
                    int snapDelay = Main.expertMode ? 28 : 34;
                    sys.SpawnExecutionerTrace(AimStart, NPC.Center, snapDelay, sys.ScaledProjectileDamage(58));
                }
            }
            else
            {
                NPC.velocity *= 0.72f;
            }

            if (Tick >= dashTicks + 12)
            {
                ChainLeft--;
                if (ChainLeft > 0)
                {
                    // Chain into next angled Executioner Trace!
                    Step = StepWindup;
                    Tick = 0;
                    AimStart = NPC.Center;
                    Vector2 dir = (targetPos - AimStart).SafeNormalize(Vector2.UnitX * NPC.direction);
                    AimEnd = AimStart + dir * (phaseNum >= 3 ? 620f : 540f);
                }
                else
                {
                    // Phase III & IV signature flourish: pulse ring with safe gaps right after final trace!
                    if (phaseNum >= 3 && Authority)
                    {
                        float gapAng = (targetPos - NPC.Center).ToRotation() + 0.42f;
                        float gapHalf = Main.expertMode ? 0.42f : 0.50f;
                        sys.SpawnPulseWave(NPC.Center, 780f, gapAng, gapHalf, false, sys.ScaledProjectileDamage(54));
                    }
                    AdvanceNextMove();
                }
                if (Authority) NPC.netUpdate = true;
            }
            return;
        }

        if (MoveIndex == 1)
        {
            // Visual Pulse Waves with deliberate Safe Gaps teaching spatial rhythm
            Pose = VelvetCantorPose.Toll;
            WindupRatio = 0f;
            NPC.velocity *= 0.86f;
            int rings = phaseNum >= 3 ? 3 : 2;
            int cadence = Main.expertMode ? 32 : 38;
            if (Authority && Tick % cadence == 1 && Tick <= rings * cadence)
            {
                int ringIdx = Tick / cadence;
                float baseAng = (targetPos - NPC.Center).ToRotation();
                float gapAng = baseAng + (ringIdx % 2 == 0 ? 0.35f : -0.45f);
                float gapHalf = Main.expertMode ? 0.43f : 0.52f;
                sys.SpawnPulseWave(NPC.Center, 860f, gapAng, gapHalf, false, sys.ScaledProjectileDamage(56));
            }
            if (Tick >= rings * cadence + 22)
                AdvanceNextMove();
            return;
        }

        // MoveIndex == 2: Paired Harmonic Stave Crescents along horizontal lanes
        Pose = VelvetCantorPose.Windup;
        WindupRatio = 0f;
        NPC.velocity *= 0.88f;
        int volleys = phaseNum >= 2 ? 3 : 2;
        int stride = Main.expertMode ? 22 : 26;
        if (Authority && Tick % stride == 1 && Tick <= volleys * stride)
        {
            int waveIdx = Tick / stride;
            float sign = targetPos.X >= NPC.Center.X ? 1f : -1f;
            float speed = Main.expertMode ? 11.5f : 9.8f;
            int dmg = sys.ScaledProjectileDamage(52);
            // Fire 2 crescents along high & low lanes, leaving an unmistakable middle or jump gap
            float[] yOffs = waveIdx % 2 == 0 ? [-92f, 92f] : [-150f, 12f];
            foreach (float dy in yOffs)
            {
                Vector2 spawn = NPC.Center + new Vector2(sign * 34f, dy * 0.45f);
                Vector2 vel = new Vector2(sign * speed, (targetPos.Y + dy - spawn.Y) * 0.015f);
                int pid = Projectile.NewProjectile(NPC.GetSource_FromAI(), spawn, vel,
                    ModContent.ProjectileType<VelvetCrescentProj>(), dmg, 0f, Main.myPlayer, phaseNum);
                if (pid >= 0 && pid < Main.maxProjectiles)
                    Main.projectile[pid].netUpdate = true;
            }
        }
        if (Tick >= volleys * stride + 20)
            AdvanceNextMove();
    }

    private void AdvanceNextMove()
    {
        MoveIndex = (MoveIndex + 1) % 3;
        Step = StepReposition;
        Tick = 0;
        ChainLeft = 0;
        if (Authority) NPC.netUpdate = true;
    }

    public override void FindFrame(int frameHeight)
    {
        int pose = Pose switch
        {
            VelvetCantorPose.Windup => 2,
            VelvetCantorPose.Dash => 3,
            VelvetCantorPose.Toll => 4,
            VelvetCantorPose.Transition => 5,
            VelvetCantorPose.Staggered => Tick < 10 ? 7 : 6,
            _ => EncounterSprites.Breathe(18)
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

        var sys = VelvetSystem.Instance;
        VelvetArt.DrawCantor(
            spriteBatch, NPC, screenPos, drawColor,
            NPC.Center,
            NPC.direction,
            Pose,
            WindupRatio,
            sys.TotalAge,
            sys.AegisActive,
            Step == StepStagger,
            NPC.oldPos,
            AimStart,
            AimEnd,
            ShowingTraceTelegraph
        );
        return false;
    }
}

/// <summary>
/// Phase II attackable Resonator Organ Pipe core. Shattering it cancels the arena-wide
/// Organ Choir Surge and staggers the Faceless Cantor for an open punish window.
/// </summary>
public sealed class VelvetResonatorNpc : ModNPC
{
    public override string Texture => "Warhammer40kMod/Content/NPCs/Bosses/MirrorShard";

    public override void SetStaticDefaults()
    {
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.Confused] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = 44;
        NPC.height = 76;
        NPC.lifeMax = 4200;
        NPC.defense = 14;
        NPC.damage = 0;
        NPC.knockBackResist = 1f;
        NPC.aiStyle = -1;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.lavaImmune = true;
        NPC.netAlways = true;
        NPC.HitSound = null;
        NPC.DeathSound = null;
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry entry)
    {
        entry.Info.Add(BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Surface);
        entry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.Warhammer40kMod.Bestiary.VelvetResonatorNpc"));
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        NPC.lifeMax = (int)(NPC.lifeMax * 0.85f * balance);
    }

    public override bool CheckActive() => false;

    public override void AI()
    {
        var sys = VelvetSystem.Instance;
        if (!sys.Active || sys.Phase != VelvetPhase.Phase2)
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

        NPC.ai[0]++;
        NPC.velocity = new Vector2(0f, MathF.Sin(NPC.ai[0] * 0.06f) * 0.65f);
        NPC.timeLeft = 300;
        if (!Main.dedServ)
            Lighting.AddLight(NPC.Center, 0.72f, 0.22f, 0.56f);
    }

    public override void OnKill()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            VelvetSystem.Instance.NotifyResonatorBroken(NPC.Center);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (NPC.IsABestiaryIconDummy)
        {
            VelvetArt.DrawResonatorCore(spriteBatch, NPC.Center - screenPos + Main.screenPosition, 1f, 0.35f, Main.GameUpdateCount, null);
            return false;
        }
        var sys = VelvetSystem.Instance;
        float surge = MathHelper.Clamp(sys.ChoirSurgeCharge / 240f, 0f, 1f);
        float hp = NPC.life / (float)Math.Max(1, NPC.lifeMax);
        Vector2? bossPos = sys.Boss?.Center;
        VelvetArt.DrawResonatorCore(spriteBatch, NPC.Center, hp, surge, sys.TotalAge, bossPos);
        return false;
    }
}

/// <summary>
/// Phase IV attackable Harmonic Shackle orbiting the active Allied Silencer Beacon.
/// Destroying it immediately surges the Silencer Beacon by +52% charge.
/// </summary>
public sealed class VelvetShackleNpc : ModNPC
{
    public override string Texture => "Warhammer40kMod/Content/NPCs/Bosses/MirrorShard";

    public override void SetStaticDefaults()
    {
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.Confused] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = 40;
        NPC.height = 40;
        NPC.lifeMax = 3600;
        NPC.defense = 12;
        NPC.damage = 0;
        NPC.knockBackResist = 1f;
        NPC.aiStyle = -1;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.lavaImmune = true;
        NPC.netAlways = true;
        NPC.HitSound = null;
        NPC.DeathSound = null;
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry entry)
    {
        entry.Info.Add(BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Surface);
        entry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.Warhammer40kMod.Bestiary.VelvetShackleNpc"));
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        NPC.lifeMax = (int)(NPC.lifeMax * 0.85f * balance);
    }

    public override bool CheckActive() => false;

    public override void AI()
    {
        var sys = VelvetSystem.Instance;
        if (!sys.Active || sys.Phase != VelvetPhase.Phase4 || !sys.BeaconActive)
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

        NPC.ai[0]++;
        float ang = NPC.ai[0] * 0.045f;
        Vector2 orbit = sys.BeaconPos + new Vector2(MathF.Cos(ang) * 82f, -44f + MathF.Sin(ang * 1.5f) * 28f);
        NPC.velocity = (orbit - NPC.Center) * 0.18f;
        NPC.timeLeft = 300;
        if (!Main.dedServ)
            Lighting.AddLight(NPC.Center, 0.88f, 0.34f, 0.68f);
    }

    public override void OnKill()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            VelvetSystem.Instance.NotifyShackleBroken(NPC.Center);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (NPC.IsABestiaryIconDummy)
        {
            Vector2 c = NPC.Center - screenPos + Main.screenPosition;
            VelvetArt.DrawShacklePrism(spriteBatch, c, 1f, Main.GameUpdateCount, c);
            return false;
        }
        var sys = VelvetSystem.Instance;
        float hp = NPC.life / (float)Math.Max(1, NPC.lifeMax);
        VelvetArt.DrawShacklePrism(spriteBatch, NPC.Center, hp, sys.TotalAge, sys.BeaconPos);
        return false;
    }
}
