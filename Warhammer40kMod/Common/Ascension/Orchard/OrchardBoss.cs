using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Bestiary;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Original faceless decaying-garden final avatar: a towering mutating conservatory rib-cage
/// organism crowned with a hollow iron lantern-bell and four articulated stinger-vine limbs.
/// Enforces 4 distinct combat phases with strict HP phase gates, burst-DPS dampening,
/// readable telegraphs, and staged collapse theatre.
/// </summary>
public sealed class OrchardColossus : ModNPC
{
    public override string Texture => "Warhammer40kMod/Content/NPCs/Bosses/BlightBud";

    private const int StepRest = 0;
    private const int StepWindup = 1;
    private const int StepStrike = 2;

    internal ushort EncounterSerial;
    internal byte CurrentPhase = 1;

    private Vector2 _launchPos;
    private Vector2 _aimPos;
    private float _recentBurst;
    private float _limbAnim;
    private float _ribOpen;
    private int _subDash;

    private int Step => (int)NPC.ai[0];
    private int StepTick => (int)NPC.ai[1];
    private int Cycle => (int)NPC.ai[2];
    private int Move => Cycle % 3;
    private float LifeRatio => NPC.life / (float)Math.Max(1, NPC.lifeMax);
    private bool Authority => Main.netMode != NetmodeID.MultiplayerClient;
    private Vector2 StrikeDir => (_aimPos - _launchPos).SafeNormalize(Vector2.UnitX * (NPC.direction == 0 ? 1 : NPC.direction));

    private int WindupDuration => (CurrentPhase, Move) switch
    {
        (1, 0) => 42, (1, 1) => 36, (1, _) => 44,
        (2, 0) => 36, (2, 1) => 44, (2, _) => 42,
        (3, 0) => 34, (3, 1) => 46, (3, _) => 40,
        (_, 0) => 30, (_, 1) => 38, _ => 36
    };

    private int StrikeDuration => (CurrentPhase, Move) switch
    {
        (1, 0) => 36, (1, 1) => 52, (1, _) => 56,
        (2, 0) => 62, (2, 1) => 54, (2, _) => 60,
        (3, 0) => 44, (3, 1) => 56, (3, _) => 54,
        (_, 0) => 40, (_, 1) => 52, _ => 48
    };

    private int RestDuration => CurrentPhase switch
    {
        1 => 46,
        2 => 40,
        3 => 36,
        _ => 30
    };

    private int ShotDamage => (Main.expertMode ? 48 : 36) + CurrentPhase * 4;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;
        NPCID.Sets.BossBestiaryPriority.Add(Type);
        NPCID.Sets.TrailCacheLength[Type] = 6;
        NPCID.Sets.TrailingMode[Type] = 0;
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.Confused] = true;
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.Poisoned] = true;
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.Venom] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = 112;
        NPC.height = 138;
        NPC.lifeMax = 78000;
        NPC.damage = 74;
        NPC.defense = 34;
        NPC.knockBackResist = 0f;
        NPC.aiStyle = -1;
        NPC.boss = true;
        NPC.noGravity = true;
        NPC.noTileCollide = false;
        NPC.lavaImmune = true;
        NPC.netAlways = true;
        NPC.npcSlots = 12f;
        NPC.value = Item.buyPrice(gold: 25);
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
        if (!Main.dedServ)
            Music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/LastLight");
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry entry)
    {
        entry.Info.Add(BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Surface);
        entry.Info.Add(new FlavorTextBestiaryInfoElement(Words.Root + "Bestiary.OrchardColossus"));
    }

    internal void ConfigureForParty(int party)
    {
        if (Main.expertMode || party <= 1) return;
        float mult = 1f + Math.Min(3, party - 1) * 0.48f + Math.Clamp(party - 4, 0, 4) * 0.18f;
        NPC.life = NPC.lifeMax = (int)MathF.Round(NPC.lifeMax * mult);
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        NPC.lifeMax = (int)(NPC.lifeMax * 0.78f * balance * bossAdjustment);
        NPC.damage = (int)(NPC.damage * 0.85f);
    }

    public override bool CheckActive() => false;

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
    {
        cooldownSlot = ImmunityCooldownID.Bosses;
        var sys = OrchardSystem.Instance;
        if (!sys.Active || sys.Stage != OrchardStage.Combat) return false;
        if (Step == StepWindup && Move == 0) return false;
        return true;
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo)
    {
        OrchardSystem.Instance.AddPlayerRot(target, CurrentPhase >= 3 ? 16f : 12f);
    }

    public override void SendExtraAI(BinaryWriter w)
    {
        w.Write(EncounterSerial);
        w.Write(CurrentPhase);
        w.Write(NPC.lifeMax);
        w.Write(NPC.life);
        w.Write(_launchPos.X); w.Write(_launchPos.Y);
        w.Write(_aimPos.X); w.Write(_aimPos.Y);
        w.Write((byte)_subDash);
    }

    public override void ReceiveExtraAI(BinaryReader r)
    {
        EncounterSerial = r.ReadUInt16();
        CurrentPhase = r.ReadByte();
        NPC.lifeMax = r.ReadInt32();
        NPC.life = r.ReadInt32();
        _launchPos = new Vector2(r.ReadSingle(), r.ReadSingle());
        _aimPos = new Vector2(r.ReadSingle(), r.ReadSingle());
        _subDash = r.ReadByte();
    }

    internal void OnPhaseEntered(byte phase)
    {
        CurrentPhase = phase;
        _recentBurst = 0f;
        _subDash = 0;
        NPC.ai[0] = StepRest;
        NPC.ai[1] = 0;
        NPC.ai[2] = 0;
        NPC.velocity *= 0.25f;
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        var sys = OrchardSystem.Instance;
        if (!sys.Active || sys.Stage != OrchardStage.Combat)
        {
            modifiers.FinalDamage *= 0f;
            return;
        }

        // A strike can reach CheckDead before either of the OnHit callbacks.
        // Cap the pre-hit damage as well as handling non-standard / DoT kills.
        if (CurrentPhase < 4)
            modifiers.SetMaxDamage(Math.Max(1, NPC.life - PhaseFloorHp()));

        // Active Heart Pods fortify the Colossus with sap-armor; destroying pods exposes the core!
        int pods = sys.CountActiveHeartPods();
        if (sys.ExposedTicks > 0)
            modifiers.FinalDamage *= CurrentPhase >= 4 ? 1.35f : 1.22f;
        else if (pods > 0)
            modifiers.FinalDamage *= MathF.Max(0.58f, 1f - pods * 0.14f);

        // Smooth anti-dogpile burst dampening so high-player/overgeared DPS still plays all 4 phases cleanly
        float burstRatio = _recentBurst / MathF.Max(1f, NPC.lifeMax * 0.11f);
        if (burstRatio > 1f)
            modifiers.FinalDamage *= MathHelper.Clamp(1f / (1f + (burstRatio - 1f) * 0.75f), 0.28f, 1f);
    }

    public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone) => TrackDamage(damageDone);
    public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone) => TrackDamage(damageDone);

    private void TrackDamage(int damageDone)
    {
        _recentBurst += damageDone;
        ClampToPhaseFloor();
    }

    private int PhaseFloorHp()
    {
        float floorFrac = CurrentPhase switch
        {
            1 => 0.75f,
            2 => 0.46f,
            3 => 0.22f,
            _ => 0f
        };
        return Math.Max(1, (int)(NPC.lifeMax * floorFrac));
    }

    private void ClampToPhaseFloor()
    {
        if (!Authority || CurrentPhase >= 4) return;
        int floorHp = PhaseFloorHp();
        if (NPC.life <= floorHp)
        {
            NPC.life = floorHp;
            NPC.dontTakeDamage = true;
            OrchardSystem.Instance.RequestPhaseTransition((byte)(CurrentPhase + 1));
            NPC.netUpdate = true;
        }
    }

    public override bool CheckDead()
    {
        var sys = OrchardSystem.Instance;
        if (!sys.Active || sys.Stage == OrchardStage.Victory)
            return true;

        if (CurrentPhase < 4)
        {
            NPC.life = PhaseFloorHp();
            NPC.dontTakeDamage = true;
            if (Authority && sys.Stage == OrchardStage.Combat)
                ClampToPhaseFloor();
            return false;
        }

        // Intercept lethal blow to play staged 4-second collapse theatre cleanly
        NPC.life = 1;
        NPC.dontTakeDamage = true;
        NPC.velocity *= 0.2f;
        if (Authority)
            sys.BeginStagedVictory(NPC.Center);
        return false;
    }

    public override void AI()
    {
        var sys = OrchardSystem.Instance;
        if (!sys.Active || sys.Serial != EncounterSerial)
        {
            if (Authority) BattleOrigin.Remove(NPC);
            return;
        }

        NPC.timeLeft = 900;
        _recentBurst = MathF.Max(0f, _recentBurst - NPC.lifeMax * 0.0022f);
        _limbAnim += 0.085f + CurrentPhase * 0.015f;
        float targetRib = Step == StepWindup ? 0.55f : Step == StepStrike ? 1f : sys.ExposedTicks > 0 ? 1.15f : 0.25f;
        _ribOpen = MathHelper.Lerp(_ribOpen, targetRib, 0.12f);

        if (!Main.dedServ)
        {
            Color glow = sys.ExposedTicks > 0 ? OrchardPalette.MedicCyan
                : CurrentPhase >= 4 ? OrchardPalette.DangerCrimson
                : OrchardPalette.BlightBright;
            Lighting.AddLight(NPC.Center, glow.ToVector3() * (0.55f + CurrentPhase * 0.12f));
        }

        // Staged Victory collapse animation
        if (sys.Stage == OrchardStage.Victory)
        {
            NPC.dontTakeDamage = true;
            NPC.velocity = Vector2.Lerp(NPC.velocity, new Vector2(MathF.Sin(sys.Tick * 0.35f) * 2.5f, 0.6f), 0.12f);
            _ribOpen = MathHelper.Lerp(_ribOpen, 1.45f, 0.08f);
            if (!Main.dedServ && sys.Tick % 6 == 0)
            {
                BattleEffects.Sparks(NPC.Center + Main.rand.NextVector2Circular(55f, 65f),
                    DustID.Torch, 4, 4.5f, 1.3f, -Vector2.UnitY * 2f);
            }
            return;
        }

        // Phase Transition metamorphosis theatre
        if (sys.Stage == OrchardStage.Transition)
        {
            NPC.dontTakeDamage = true;
            Vector2 hover = sys.Center - new Vector2(0f, 170f + MathF.Sin(sys.Tick * 0.09f) * 16f);
            NPC.velocity = Vector2.Lerp(NPC.velocity, (hover - NPC.Center) * 0.08f, 0.16f);
            _ribOpen = 0.4f + 0.9f * MathF.Sin(MathHelper.Clamp(sys.Tick / (float)OrchardSystem.TransitionLength, 0f, 1f) * MathHelper.Pi);
            return;
        }

        if (sys.Stage != OrchardStage.Combat)
        {
            NPC.dontTakeDamage = true;
            NPC.velocity *= 0.85f;
            return;
        }

        NPC.dontTakeDamage = false;
        ClampToPhaseFloor();
        if (sys.Stage != OrchardStage.Combat) return;

        // Target acquisition
        if (Step == StepRest || !NPC.HasValidTarget || Main.player[NPC.target].dead)
            NPC.TargetClosest(false);
        if (!NPC.HasValidTarget)
        {
            NPC.velocity = Vector2.Lerp(NPC.velocity, Vector2.Zero, 0.1f);
            return;
        }

        Player target = Main.player[NPC.target];
        NPC.direction = NPC.spriteDirection = (Step != StepRest && Move == 0 ? StrikeDir.X : (target.Center.X - NPC.Center.X)) < 0 ? -1 : 1;
        NPC.ai[1]++;

        switch (Step)
        {
            case StepRest:
                Reposition(target, sys);
                if (StepTick >= RestDuration)
                {
                    _launchPos = NPC.Center;
                    _aimPos = target.Center + target.velocity * (Move == 0 ? 10f : 6f);
                    _subDash = 0;
                    EnterStep(StepWindup);
                    BattleEffects.Play(Move == 0 ? "Lock" : "Overload", NPC.Center, 0.58f, Move == 0 ? 0.12f : -0.15f);
                }
                break;

            case StepWindup:
                NPC.velocity *= 0.84f;
                int freezeCutoff = Math.Max(10, WindupDuration - 14);
                if (StepTick < freezeCutoff)
                {
                    _launchPos = NPC.Center;
                    Vector2 lead = Move == 0 ? target.velocity * 10f : target.velocity * 5f;
                    _aimPos = Vector2.Lerp(_aimPos, target.Center + lead, 0.24f);
                }
                if (StepTick >= WindupDuration)
                    EnterStep(StepStrike);
                break;

            case StepStrike:
                ExecuteMove(target, sys);
                if (StepTick >= StrikeDuration)
                {
                    NPC.velocity *= 0.35f;
                    NPC.ai[2]++;
                    EnterStep(StepRest);
                }
                break;
        }
    }

    private void EnterStep(int next)
    {
        NPC.ai[0] = next;
        NPC.ai[1] = 0;
        if (Authority) NPC.netUpdate = true;
    }

    private void Reposition(Player target, OrchardSystem sys)
    {
        int side = NPC.Center.X < target.Center.X ? -1 : 1;
        float distX = Move switch { 0 => 360f, 1 => 290f, _ => 220f };
        float heightY = Move switch { 0 => -95f, 1 => -185f, _ => -240f };
        Vector2 dest = target.Center + new Vector2(side * distX, heightY);
        // Keep boss comfortably inside arena horizontal span
        dest.X = MathHelper.Clamp(dest.X, sys.Center.X - 680f, sys.Center.X + 680f);
        dest.Y = MathHelper.Clamp(dest.Y, sys.Center.Y - 420f, sys.Center.Y - 64f);

        Vector2 delta = dest - NPC.Center;
        float topSpeed = 9.5f + CurrentPhase * 1.4f;
        Vector2 desired = delta.SafeNormalize(Vector2.Zero) * MathF.Min(topSpeed, delta.Length() * 0.08f);
        NPC.velocity = Vector2.Lerp(NPC.velocity, desired, 0.14f);
    }

    private void ExecuteMove(Player target, OrchardSystem sys)
    {
        int t = StepTick;
        int dmg = ShotDamage;

        if (Move == 0)
        {
            // High-speed Stinger Lunge (Phase II chains a second angled lunge!)
            float rushSpeed = CurrentPhase switch { 1 => 18.5f, 2 => 19.5f, 3 => 20.5f, _ => 22f };
            if (CurrentPhase == 2 && t == 32 && _subDash == 0)
            {
                _subDash = 1;
                _launchPos = NPC.Center;
                _aimPos = target.Center + target.velocity * 6f;
                BattleEffects.Play("Rush", NPC.Center, 0.78f, 0.14f);
                if (Authority) NPC.netUpdate = true;
            }
            if (t == 1)
            {
                BattleEffects.Play("Rush", NPC.Center, 0.82f, -0.05f);
                BattleEffects.Kick(NPC.Center, 4.5f, 1100f);
            }

            bool dashing = CurrentPhase == 2 ? (t <= 26 || (t >= 34 && t <= 56)) : (t <= 28);
            NPC.velocity = dashing ? StrikeDir * rushSpeed : NPC.velocity * 0.84f;

            // Trailing stinger thorns or Phase III corrosive sap drops
            if (Authority && dashing && t % 8 == 4)
            {
                Vector2 perp = new(-StrikeDir.Y, StrikeDir.X);
                if (CurrentPhase >= 3)
                {
                    OrchardHazardProj.Fire(NPC, NPC.Center, new Vector2(perp.X * 2.2f, -3.4f), OrchardHazardKind.SapGlob, dmg - 4);
                }
                else
                {
                    OrchardHazardProj.Fire(NPC, NPC.Center, perp * 5.2f, OrchardHazardKind.RootThorn, dmg - 6);
                    OrchardHazardProj.Fire(NPC, NPC.Center, -perp * 5.2f, OrchardHazardKind.RootThorn, dmg - 6);
                }
            }
            return;
        }

        if (Move == 1)
        {
            NPC.velocity *= 0.88f;
            if (CurrentPhase == 1)
            {
                // Phase I: Staggered Tri-Whip Stinger Fan
                if (t is 1 or 18 or 35)
                {
                    BattleEffects.Play("Cleave", NPC.Center, 0.74f, 0.18f);
                    if (Authority)
                    {
                        Vector2 dir = (target.Center - NPC.Center).SafeNormalize(StrikeDir);
                        int count = Main.expertMode ? 5 : 3;
                        for (int i = 0; i < count; i++)
                        {
                            float off = (i - (count - 1) * 0.5f) * 0.22f;
                            OrchardHazardProj.Fire(NPC, NPC.Center, dir.RotatedBy(off) * 11.2f, OrchardHazardKind.Stinger, dmg);
                        }
                    }
                }
            }
            else if (CurrentPhase == 2)
            {
                // Phase II: Expanding Blight Pollen Ring with a deliberate wide dodge corridor
                if (t is 1 or 28)
                {
                    BattleEffects.Play("Spit", NPC.Center, 0.78f, -0.22f);
                    if (Authority)
                    {
                        float gapAngle = (target.Center - NPC.Center).ToRotation() + (t == 1 ? 0.28f : -0.28f);
                        int rays = Main.expertMode ? 12 : 10;
                        for (int i = 0; i < rays; i++)
                        {
                            float ang = gapAngle + MathHelper.TwoPi * i / rays;
                            float diff = MathF.Abs(MathHelper.WrapAngle(ang - gapAngle));
                            if (diff < 0.44f) continue; // Guaranteed safe corridor!
                            OrchardHazardProj.Fire(NPC, NPC.Center, ang.ToRotationVector2() * 6.2f, OrchardHazardKind.SporeOrb, dmg - 2);
                        }
                    }
                }
            }
            else if (CurrentPhase == 3)
            {
                // Phase III: Corrupted Greenhouse Glass-Shard Prism Fan
                if (t is 1 or 20 or 39)
                {
                    BattleEffects.Play("Split", NPC.Center, 0.76f, 0.15f);
                    if (Authority)
                    {
                        Vector2 dir = (target.Center - NPC.Center).SafeNormalize(StrikeDir);
                        int count = Main.expertMode ? 6 : 4;
                        for (int i = 0; i < count; i++)
                        {
                            float off = (i - (count - 1) * 0.5f) * 0.19f;
                            OrchardHazardProj.Fire(NPC, NPC.Center, dir.RotatedBy(off) * 10.6f, OrchardHazardKind.GlassShard, dmg);
                        }
                    }
                }
            }
            else
            {
                // Phase IV: Overripe Bloom Barrage (alternating Stingers & Spore Orbs)
                if (t is 1 or 24)
                {
                    BattleEffects.Play("Roar", NPC.Center, 0.72f, 0.15f);
                    if (Authority)
                    {
                        Vector2 dir = (target.Center - NPC.Center).SafeNormalize(StrikeDir);
                        int rays = Main.expertMode ? 10 : 8;
                        for (int i = 0; i < rays; i++)
                        {
                            float ang = dir.ToRotation() + MathHelper.TwoPi * i / rays + (t == 24 ? 0.25f : 0f);
                            var kind = i % 2 == 0 ? OrchardHazardKind.Stinger : OrchardHazardKind.SporeOrb;
                            OrchardHazardProj.Fire(NPC, NPC.Center, ang.ToRotationVector2() * (kind == OrchardHazardKind.Stinger ? 9.8f : 5.8f), kind, dmg);
                        }
                    }
                }
            }
            return;
        }

        // Move 2: Arena Ecosystem Signature per phase
        if (CurrentPhase == 1)
        {
            // Mire Vault & Root Slam + spawns flanking Heart Pod to teach cleanse mechanic
            const int arcTicks = 30;
            if (t <= arcTicks)
            {
                float u = t / (float)arcTicks;
                Vector2 dest = new(_aimPos.X, sys.Center.Y - 76f);
                Vector2 arc = Vector2.Lerp(_launchPos, dest, u) - Vector2.UnitY * (u * (1f - u) * 520f);
                NPC.velocity = arc - NPC.Center;
            }
            else
            {
                NPC.velocity *= 0.72f;
            }

            if (t == arcTicks + 1)
            {
                BattleEffects.Play("Landing", NPC.Bottom, 0.88f, -0.18f);
                BattleEffects.Kick(NPC.Bottom, 7.5f, 1300f);
                if (Authority)
                {
                    for (int s = -1; s <= 1; s += 2)
                    {
                        OrchardHazardProj.Fire(NPC, NPC.Bottom - Vector2.UnitY * 14f, new Vector2(s * 7.8f, -2.5f), OrchardHazardKind.RootThorn, dmg);
                        OrchardHazardProj.Fire(NPC, NPC.Bottom - Vector2.UnitY * 14f, new Vector2(s * 5.2f, -6.2f), OrchardHazardKind.SapGlob, dmg - 4);
                    }
                    int side = target.Center.X >= sys.Center.X ? -1 : 1;
                    sys.SpawnHeartPod(sys.Center + new Vector2(side * 250f, -40f));
                }
            }
        }
        else
        {
            // Phases II-IV: Tethered Root-Burst & Heart Pod Seeding
            NPC.velocity *= 0.85f;
            if (t == 1 && Authority)
            {
                sys.SpawnRootSpike(target.Bottom, (byte)(CurrentPhase >= 3 ? 1 : 0));
                sys.SpawnRootSpike(target.Bottom + new Vector2(180f, 0f), 0);
                sys.SpawnRootSpike(target.Bottom - new Vector2(180f, 0f), 0);
                int side = Cycle % 2 == 0 ? -1 : 1;
                sys.SpawnHeartPod(sys.Center + new Vector2(side * 240f, -60f));
                if (CurrentPhase >= 4)
                    sys.SpawnHeartPod(sys.Center + new Vector2(-side * 240f, -60f));
            }
            if (t is 14 or 32)
            {
                BattleEffects.Play("Las", NPC.Center, 0.62f, -0.25f);
                if (Authority)
                {
                    Vector2 dir = (target.Center - NPC.Center).SafeNormalize(StrikeDir);
                    for (int k = -1; k <= 1; k++)
                        OrchardHazardProj.Fire(NPC, NPC.Center, dir.RotatedBy(k * 0.24f) * 10.2f, OrchardHazardKind.Stinger, dmg);
                }
            }
        }
    }

    // =========================================================================
    // Original Organic Gargantuan Botanical Avatar — Baked 2x2 Pixel Renderer
    // =========================================================================

    public override bool PreDraw(SpriteBatch sb, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ) return false;
        var sys = OrchardSystem.Instance;
        bool bestiary = NPC.IsABestiaryIconDummy;
        Vector2 c = NPC.Center;
        float bob = MathF.Sin(_limbAnim * 0.65f) * 5.5f;
        Vector2 bodyCenter = c + new Vector2(0f, bob);
        int facing = NPC.direction == 0 ? 1 : NPC.direction;
        bool exposed = !bestiary && sys.Active && sys.ExposedTicks > 0;
        bool collapsing = !bestiary && sys.Active && sys.Stage == OrchardStage.Victory;
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float glowK = 0.45f + 0.55f * flash;

        // 1. Readable combat telegraph lines (drawn behind body, untouched gameplay clarity)
        if (!bestiary && Step == StepWindup && sys.Stage == OrchardStage.Combat)
            DrawTelegraph(sb, MathHelper.Clamp(StepTick / (float)Math.Max(1, WindupDuration), 0f, 1f));

        if (!OrchardPixelArt.EnsureBossReady())
            return false;

        SpriteEffects flip = facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        float pulse = 0.65f + 0.35f * MathF.Sin(_limbAnim * 2.2f);

        // Dynamic focal color for luminous wound, mandibles, scythe edge & antlers
        Color woundCol = exposed ? OrchardPalette.MedicCyan
            : collapsing ? OrchardPalette.FlameMid
            : (CurrentPhase >= 4 || Step == StepStrike) ? OrchardPalette.DangerCrimson
            : OrchardPalette.DangerAmber;
        Color hotCore = exposed ? OrchardPalette.MedicCore
            : collapsing ? OrchardPalette.FlameCore
            : OrchardPalette.DangerCore;

        // Subtle predatory lean during windup/strike & jitter during Victory collapse
        float bodyTilt = Step == StepWindup ? -facing * 0.08f
            : Step == StepStrike ? facing * 0.10f
            : MathF.Sin(_limbAnim * 0.45f) * 0.03f;
        if (collapsing)
            bodyCenter += new Vector2(MathF.Sin(Main.GameUpdateCount * 0.9f) * 3f, 0f);

        // 2. Dash afterimages during Stinger Lunge (true organic silhouette!)
        if (!bestiary && Step == StepStrike && Move == 0)
        {
            Vector2 torsoOrg = new(OrchardPixelArt.BossTorsoW, OrchardPixelArt.BossTorsoH);
            for (int k = NPC.oldPos.Length - 1; k >= 1; k -= 2)
            {
                if (NPC.oldPos[k] == Vector2.Zero) continue;
                Vector2 ghost = OrchardPx.Snap2(NPC.oldPos[k] + NPC.Size * 0.5f) - screenPos;
                float a = (1f - k / (float)NPC.oldPos.Length) * 0.36f * glowK;
                sb.Draw(OrchardPixelArt.BossTorsoSkin, ghost, null, OrchardPalette.BlightMid * a, bodyTilt, torsoOrg, 1f, flip, 0f);
                if (OrchardPixelArt.BossTorsoGlow != null)
                    sb.Draw(OrchardPixelArt.BossTorsoGlow, ghost, null, OrchardPx.Additive(woundCol, a * 1.15f), bodyTilt, torsoOrg, 1f, flip, 0f);
            }
        }

        Vector2 baseScreen = OrchardPx.Snap2(bodyCenter) - screenPos;

        // 3. Phase III-IV Dorsal Shattered Gothic Glass-Spire Antlers (asymmetrical!)
        if (CurrentPhase >= 3 && !bestiary)
        {
            DrawDorsalAntlers(sb, baseScreen, facing, bodyTilt, woundCol, pulse, glowK);
        }

        // 4. Organic Swaying Root-Thorn Tendrils beneath the jagged leaf-skirt
        DrawRootTendrils(sb, bodyCenter, screenPos, facing, woundCol, pulse, glowK, reduced);

        // 5. Back Articulated Briar-Lance Arm (behind torso for true depth)
        DrawArticulatedArm(sb, bodyCenter, screenPos, facing, isFront: false, woundCol, hotCore, pulse, glowK);

        // 6. Gargantuan Asymmetrical Torso, Layered Leaf Mantle & Luminous Wound
        Vector2 torsoOrigin = new(OrchardPixelArt.BossTorsoW, OrchardPixelArt.BossTorsoH);
        float breatheScale = 1f + 0.025f * MathF.Sin(_limbAnim * 2.1f);
        Color bodyTint = bestiary ? Color.White : Color.Lerp(drawColor, Color.White, 0.42f);
        sb.Draw(OrchardPixelArt.BossTorsoSkin, baseScreen, null, bodyTint, bodyTilt, torsoOrigin, breatheScale, flip, 0f);

        // Blazing pulsing luminous wound & radiating bark cracks
        if (OrchardPixelArt.BossTorsoGlow != null)
        {
            float woundIntensity = MathHelper.Clamp((0.55f + 0.35f * pulse + _ribOpen * 0.25f) * glowK, 0f, 1.15f);
            sb.Draw(OrchardPixelArt.BossTorsoGlow, baseScreen, null, OrchardPx.Additive(woundCol, MathF.Min(1f, woundIntensity)),
                bodyTilt, torsoOrigin, breatheScale, flip, 0f);
            sb.Draw(OrchardPixelArt.BossTorsoGlow, baseScreen, null, OrchardPx.Additive(hotCore, MathF.Min(1f, woundIntensity * 0.55f)),
                bodyTilt, torsoOrigin, breatheScale * 0.96f, flip, 0f);
        }

        // 7. Articulated Opening Armored Rib-Carapace Flaps over the Luminous Wound
        DrawRibFlaps(sb, baseScreen, facing, bodyTilt, bodyTint);

        // 8. Faceless Crowned Reliquary Cowl + Animated Serrated Botanical Mandibles
        DrawHeadAndMandibles(sb, baseScreen, facing, bodyTilt, bodyTint, woundCol, hotCore, pulse, glowK);

        // 9. Front Articulated Heavy Thorn-Scythe Arm (larger asymmetrical predator limb!)
        DrawArticulatedArm(sb, bodyCenter, screenPos, facing, isFront: true, woundCol, hotCore, pulse, glowK);

        // 10. Exposed Core stagger rings (crystal clear punish cue!)
        if (exposed)
        {
            float ringR = 82f + MathF.Sin(Main.GameUpdateCount * 0.2f) * 6f;
            ArsenalFx.ShockRing(bodyCenter, ringR, OrchardPalette.MedicCyan, OrchardPalette.MedicCore, 3f, 20, 0.88f);
        }

        return false;
    }

    private void DrawDorsalAntlers(
        SpriteBatch sb, Vector2 baseScreen, int facing, float bodyTilt, Color glowCol, float pulse, float glowK)
    {
        Texture2D skin = OrchardPixelArt.BossAntlerSkin;
        Texture2D glow = OrchardPixelArt.BossAntlerGlow;
        if (skin == null) return;

        float sway = MathF.Sin(_limbAnim * 0.9f) * 0.05f;
        float tierScale = CurrentPhase >= 4 ? 1.12f : 0.98f;

        // Tall crooked back-shoulder antler sweeping upward/outward
        Vector2 backRoot = baseScreen + new Vector2(-facing * 36f, -52f);
        SpriteEffects backFlip = facing > 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Vector2 backOrig = facing > 0
            ? new Vector2((OrchardPixelArt.BossAntlerW - 8f) * OrchardPixelArt.BakeScale, 58f * OrchardPixelArt.BakeScale)
            : new Vector2(8f * OrchardPixelArt.BakeScale, 58f * OrchardPixelArt.BakeScale);
        float backRot = bodyTilt - facing * (0.18f + sway);
        sb.Draw(skin, backRoot, null, Color.White, backRot, backOrig, tierScale * 1.08f, backFlip, 0f);
        if (glow != null)
            sb.Draw(glow, backRoot, null, OrchardPx.Additive(glowCol, 0.82f * pulse * glowK), backRot, backOrig, tierScale * 1.08f, backFlip, 0f);

        // Shorter angled front-shoulder antler for strong silhouette asymmetry
        Vector2 frontRoot = baseScreen + new Vector2(facing * 34f, -44f);
        SpriteEffects frontFlip = facing > 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
        Vector2 frontOrig = facing > 0
            ? new Vector2(8f * OrchardPixelArt.BakeScale, 58f * OrchardPixelArt.BakeScale)
            : new Vector2((OrchardPixelArt.BossAntlerW - 8f) * OrchardPixelArt.BakeScale, 58f * OrchardPixelArt.BakeScale);
        float frontRot = bodyTilt + facing * (0.28f - sway * 0.8f);
        sb.Draw(skin, frontRoot, null, Color.White, frontRot, frontOrig, tierScale * 0.90f, frontFlip, 0f);
        if (glow != null)
            sb.Draw(glow, frontRoot, null, OrchardPx.Additive(glowCol, 0.72f * pulse * glowK), frontRot, frontOrig, tierScale * 0.90f, frontFlip, 0f);
    }

    private void DrawRootTendrils(
        SpriteBatch sb, Vector2 bodyCenter, Vector2 screenPos, int facing, Color tipGlow, float pulse, float glowK, bool reduced)
    {
        int count = reduced ? 4 : (CurrentPhase >= 2 ? 6 : 4);
        int segs = reduced ? 5 : 7;

        for (int i = 0; i < count; i++)
        {
            float side = (i % 2 == 0) ? -1f : 1f;
            int tier = i / 2;
            float spread = (18f + tier * 16f) * side;
            float len = 62f + tier * 16f + (i % 3) * 10f;
            float phase = _limbAnim * 1.15f + i * 1.35f;

            Vector2 prev = bodyCenter + new Vector2(spread * 0.85f - facing * 4f, 52f + tier * 4f);
            for (int s = 1; s <= segs; s++)
            {
                float q = s / (float)segs;
                float wave = MathF.Sin(phase - q * 4.2f) * (8f + 16f * q);
                Vector2 cur = bodyCenter + new Vector2(
                    spread * (0.9f + 0.55f * q) + wave - facing * (6f * q),
                    52f + len * q);

                float thick = MathF.Max(2f, 10f * (1f - q * 0.65f));
                DrawScreenLine(sb, prev - screenPos, cur - screenPos, OrchardPixelArt.Ink, thick + 4f);
                Color segCol = (s % 2 == 0) ? OrchardPixelArt.BarkDark : OrchardPixelArt.LeafDeep;
                DrawScreenLine(sb, prev - screenPos, cur - screenPos, segCol, thick);
                DrawScreenLine(sb, prev - screenPos, cur - screenPos, OrchardPixelArt.BarkMid, MathF.Max(2f, thick * 0.35f));

                // Sharp asymmetrical thorn barbs sticking off alternating joints
                if (s % 2 == 1 && s < segs)
                {
                    Vector2 dir = (cur - prev).SafeNormalize(Vector2.UnitY);
                    Vector2 perp = new(-dir.Y, dir.X);
                    float bSide = ((i + s) % 2 == 0) ? 1f : -1f;
                    Vector2 barb = cur + (perp * bSide * 9f) + dir * 3f;
                    DrawScreenLine(sb, cur - screenPos, barb - screenPos, OrchardPixelArt.Ink, 5f);
                    DrawScreenLine(sb, cur - screenPos, barb - screenPos, OrchardPixelArt.LeafMid, 2f);
                }

                if (s == segs)
                {
                    // Glowing thorny sap-tip
                    Vector2 p = OrchardPx.Snap2(cur) - screenPos;
                    sb.Draw(TextureAssets.MagicPixel.Value, p, new Rectangle(0, 0, 1, 1),
                        OrchardPx.Additive(tipGlow, 0.85f * pulse * glowK), 0f, new Vector2(0.5f, 0.5f), new Vector2(6f, 6f), SpriteEffects.None, 0f);
                }
                prev = cur;
            }
        }
    }

    private void DrawRibFlaps(SpriteBatch sb, Vector2 baseScreen, int facing, float bodyTilt, Color bodyTint)
    {
        Texture2D flapL = OrchardPixelArt.BossFlapLSkin;
        Texture2D flapR = OrchardPixelArt.BossFlapRSkin;
        if (flapL == null || flapR == null) return;

        float open = MathHelper.Clamp(_ribOpen, 0f, 1.4f);
        float spread = 38f + open * 14f;
        float hinge = open * 0.34f;
        SpriteEffects flip = facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        // Back-side armored rib flap
        Vector2 posBack = baseScreen + new Vector2(-facing * spread, 8f);
        Vector2 origBack = facing > 0
            ? new Vector2(5f * OrchardPixelArt.BakeScale, 22f * OrchardPixelArt.BakeScale)
            : new Vector2((OrchardPixelArt.BossFlapW - 5f) * OrchardPixelArt.BakeScale, 22f * OrchardPixelArt.BakeScale);
        sb.Draw(flapL, posBack, null, bodyTint, bodyTilt - facing * hinge, origBack, 1f, flip, 0f);

        // Front-side gnarled rib flap
        Vector2 posFront = baseScreen + new Vector2(facing * spread, 12f);
        Vector2 origFront = facing > 0
            ? new Vector2((OrchardPixelArt.BossFlapW - 5f) * OrchardPixelArt.BakeScale, 22f * OrchardPixelArt.BakeScale)
            : new Vector2(5f * OrchardPixelArt.BakeScale, 22f * OrchardPixelArt.BakeScale);
        sb.Draw(flapR, posFront, null, bodyTint, bodyTilt + facing * hinge, origFront, 1f, flip, 0f);
    }

    private void DrawHeadAndMandibles(
        SpriteBatch sb, Vector2 baseScreen, int facing, float bodyTilt, Color bodyTint,
        Color woundCol, Color hotCore, float pulse, float glowK)
    {
        Texture2D headSkin = OrchardPixelArt.BossHeadSkin;
        Texture2D headGlow = OrchardPixelArt.BossHeadGlow;
        Texture2D mandSkin = OrchardPixelArt.BossMandibleSkin;
        Texture2D mandGlow = OrchardPixelArt.BossMandibleGlow;
        if (headSkin == null) return;

        SpriteEffects flip = facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        float nod = MathF.Sin(_limbAnim * 0.85f) * 0.05f;
        float headRot = bodyTilt * 0.85f + nod + (Step == StepStrike ? facing * 0.10f : 0f);
        Vector2 headPos = baseScreen + new Vector2(facing * 6f, -64f);
        Vector2 headOrigin = new(OrchardPixelArt.BossHeadW, 46f * OrchardPixelArt.BakeScale);

        sb.Draw(headSkin, headPos, null, bodyTint, headRot, headOrigin, 1.04f, flip, 0f);
        if (headGlow != null)
        {
            sb.Draw(headGlow, headPos, null, OrchardPx.Additive(woundCol, 0.85f * pulse * glowK), headRot, headOrigin, 1.04f, flip, 0f);
            sb.Draw(headGlow, headPos, null, OrchardPx.Additive(hotCore, 0.45f * pulse * glowK), headRot, headOrigin, 1.02f, flip, 0f);
        }

        // Articulated Twin Serrated Botanical Mandibles snapping below the hollow cowl!
        if (mandSkin != null)
        {
            float snap = Step == StepWindup ? 0.36f : Step == StepStrike ? 0.48f : 0.10f;
            float jawOpen = snap + _ribOpen * 0.24f + MathF.Sin(_limbAnim * 2.4f) * 0.06f;

            // Front (slightly larger) mandible
            Vector2 mFront = headPos + new Vector2(facing * 14f, -4f);
            Vector2 origFront = facing > 0
                ? new Vector2(5f * OrchardPixelArt.BakeScale, 5f * OrchardPixelArt.BakeScale)
                : new Vector2((OrchardPixelArt.BossMandibleW - 5f) * OrchardPixelArt.BakeScale, 5f * OrchardPixelArt.BakeScale);
            float rFront = headRot - facing * jawOpen;
            sb.Draw(mandSkin, mFront, null, bodyTint, rFront, origFront, 1.06f, flip, 0f);
            if (mandGlow != null)
                sb.Draw(mandGlow, mFront, null, OrchardPx.Additive(woundCol, 0.80f * pulse * glowK), rFront, origFront, 1.06f, flip, 0f);

            // Back mandible (mirrored, tucked asymmetrically)
            Vector2 mBack = headPos + new Vector2(-facing * 12f, -2f);
            SpriteEffects invFlip = facing > 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            Vector2 origBack = facing > 0
                ? new Vector2((OrchardPixelArt.BossMandibleW - 5f) * OrchardPixelArt.BakeScale, 5f * OrchardPixelArt.BakeScale)
                : new Vector2(5f * OrchardPixelArt.BakeScale, 5f * OrchardPixelArt.BakeScale);
            float rBack = headRot + facing * (jawOpen * 0.9f);
            sb.Draw(mandSkin, mBack, null, bodyTint * 0.92f, rBack, origBack, 0.94f, invFlip, 0f);
            if (mandGlow != null)
                sb.Draw(mandGlow, mBack, null, OrchardPx.Additive(woundCol, 0.72f * pulse * glowK), rBack, origBack, 0.94f, invFlip, 0f);
        }
    }

    private void DrawArticulatedArm(
        SpriteBatch sb, Vector2 bodyCenter, Vector2 screenPos, int facing, bool isFront,
        Color woundCol, Color hotCore, float pulse, float glowK)
    {
        Texture2D segSkin = OrchardPixelArt.BossArmSegSkin;
        Texture2D scytheSkin = OrchardPixelArt.BossScytheSkin;
        Texture2D scytheGlow = OrchardPixelArt.BossScytheGlow;
        if (segSkin == null || scytheSkin == null) return;

        float s = isFront ? facing : -facing;
        float armScale = isFront ? 1.08f : 0.92f;
        float recoil = Step == StepWindup ? -22f : Step == StepStrike ? 30f : 0f;
        float swing = MathF.Sin(_limbAnim * 1.05f + (isFront ? 0.4f : 2.5f)) * 12f;

        Vector2 shoulder = bodyCenter + new Vector2(s * (isFront ? 42f : 48f), isFront ? -12f : -22f);
        Vector2 elbow = shoulder + new Vector2(
            s * (34f + _ribOpen * 12f) + facing * recoil * 0.45f,
            (isFront ? -8f : -20f) + swing);
        Vector2 wrist = elbow + new Vector2(
            facing * ((isFront ? 38f : 32f) + recoil),
            (isFront ? 22f : 14f) - swing * 0.55f);
        Vector2 bladeAim = wrist + new Vector2(facing * (44f + recoil * 0.4f), isFront ? 12f : -6f);

        SpriteEffects armFlip = SpriteEffects.None;
        Vector2 segOrig = new(5f * OrchardPixelArt.BakeScale, 10f * OrchardPixelArt.BakeScale);
        Vector2 scytheOrig = new(6f * OrchardPixelArt.BakeScale,
            (facing < 0 ? (OrchardPixelArt.BossScytheH - 11f) : 11f) * OrchardPixelArt.BakeScale);
        Color tint = isFront ? Color.White : new Color(208, 212, 206);

        // Upper armored segment (shoulder -> elbow)
        Vector2 d1 = elbow - shoulder;
        float r1 = d1.ToRotation();
        float sx1 = MathHelper.Clamp(d1.Length() / (25f * OrchardPixelArt.BakeScale), 0.72f, 1.35f) * armScale;
        SpriteEffects f1 = MathF.Cos(r1) < 0f ? SpriteEffects.FlipVertically : armFlip;
        sb.Draw(segSkin, OrchardPx.Snap2(shoulder) - screenPos, null, tint, r1, segOrig, new Vector2(sx1, armScale), f1, 0f);

        // Forearm armored segment (elbow -> wrist)
        Vector2 d2 = wrist - elbow;
        float r2 = d2.ToRotation();
        float sx2 = MathHelper.Clamp(d2.Length() / (25f * OrchardPixelArt.BakeScale), 0.72f, 1.35f) * armScale;
        SpriteEffects f2 = MathF.Cos(r2) < 0f ? SpriteEffects.FlipVertically : armFlip;
        sb.Draw(segSkin, OrchardPx.Snap2(elbow) - screenPos, null, tint, r2, segOrig, new Vector2(sx2, armScale * 0.92f), f2, 0f);

        // Sweeping Curved Botanical Thorn-Scythe Blade (wrist -> bladeAim)
        float r3 = (bladeAim - wrist).ToRotation();
        SpriteEffects f3 = facing < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 wPos = OrchardPx.Snap2(wrist) - screenPos;
        float bladeScale = isFront ? 1.12f : 0.96f;
        sb.Draw(scytheSkin, wPos, null, tint, r3, scytheOrig, bladeScale, f3, 0f);
        if (scytheGlow != null)
        {
            float bladeHeat = Step is StepWindup or StepStrike ? 1.0f : (0.58f + 0.35f * pulse);
            sb.Draw(scytheGlow, wPos, null, OrchardPx.Additive(woundCol, MathF.Min(1f, bladeHeat * glowK)), r3, scytheOrig, bladeScale, f3, 0f);
            if (Step is StepWindup or StepStrike)
                sb.Draw(scytheGlow, wPos, null, OrchardPx.Additive(hotCore, 0.55f * glowK), r3, scytheOrig, bladeScale, f3, 0f);
        }
    }

    private static void DrawScreenLine(SpriteBatch sb, Vector2 a, Vector2 b, Color color, float thickness)
    {
        Vector2 sa = OrchardPx.Snap2(a);
        Vector2 sbPt = OrchardPx.Snap2(b);
        Vector2 d = sbPt - sa;
        float len = d.Length();
        if (len < 0.5f) return;
        float t = MathF.Max(2f, MathF.Round(thickness * 0.5f) * 2f);
        sb.Draw(TextureAssets.MagicPixel.Value, sa, new Rectangle(0, 0, 1, 1), color, d.ToRotation(),
            new Vector2(0f, 0.5f), new Vector2(len, t), SpriteEffects.None, 0f);
    }

    private void DrawTelegraph(SpriteBatch sb, float frac)
    {
        Color warn = Color.Lerp(OrchardPalette.DangerAmber, OrchardPalette.DangerCrimson, frac);
        if (Move == 0)
        {
            // High-speed Stinger Lunge lane
            Vector2 end = _launchPos + StrikeDir * 580f;
            OrchardPx.WorldLine(sb, _launchPos, end, warn * (0.16f + 0.16f * frac), 54f);
            OrchardPx.WorldLine(sb, _launchPos, end, warn * 0.92f, 4f);
            BattleEffects.Sight(_aimPos, 32f - frac * 12f, warn, frac * 2.6f);
        }
        else if (Move == 1)
        {
            // Converging radial burst ring around Colossus
            BattleEffects.Ring(NPC.Center, 130f - frac * 54f, warn * 0.85f, 3f, 24);
            BattleEffects.Sight(_aimPos, 24f, warn, -frac * 2f);
        }
        else
        {
            // Vault slam or Root-tether ground brackets
            var sys = OrchardSystem.Instance;
            Vector2 floor = new(_aimPos.X, sys.Center.Y);
            EngineEffects.GroundBrackets(floor, 88f, 34f, warn * (0.6f + 0.4f * frac), 3f);
            BattleEffects.Ring(NPC.Center, 72f + frac * 38f, OrchardPalette.BlightBright * 0.78f, 3f, 20);
        }
    }
}

/// <summary>
/// Destructible vascular Heart Pod tethered to the Colossus and Sky Greenhouse.
/// While alive, fortifies the Colossus and accelerates Rot attrition.
/// Shattering it purges Rot, heals defenders, staggers the Colossus, and in Phase IV
/// triggers Allied Flamethrower Overload + extends the Annihilation Timer!
/// </summary>
public sealed class OrchardHeartPod : ModNPC
{
    public override string Texture => "Warhammer40kMod/Content/NPCs/Bosses/BlightBud";

    internal ushort EncounterSerial;
    internal byte PhaseTier = 1;

    private int Age => (int)NPC.ai[0];

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.Confused] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = 48;
        NPC.height = 54;
        NPC.lifeMax = 2600;
        NPC.defense = 12;
        NPC.damage = 0;
        NPC.knockBackResist = 0f;
        NPC.aiStyle = -1;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.lavaImmune = true;
        NPC.netAlways = true;
        NPC.npcSlots = 0.25f;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry entry)
    {
        entry.Info.Add(new FlavorTextBestiaryInfoElement(Words.Root + "Bestiary.OrchardHeartPod"));
    }

    internal void ConfigureLife(int party, byte phase)
    {
        int baseHp = (Main.expertMode ? 3200 : 2400) + phase * 450;
        float mult = Main.expertMode ? 1f : (1f + Math.Min(3, party - 1) * 0.32f);
        NPC.life = NPC.lifeMax = (int)(baseHp * mult);
    }

    public override bool CheckActive() => false;
    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;

    public override void SendExtraAI(BinaryWriter w)
    {
        w.Write(EncounterSerial);
        w.Write(PhaseTier);
    }

    public override void ReceiveExtraAI(BinaryReader r)
    {
        EncounterSerial = r.ReadUInt16();
        PhaseTier = r.ReadByte();
    }

    public override void AI()
    {
        var sys = OrchardSystem.Instance;
        if (!sys.Active || sys.Serial != EncounterSerial || sys.Ending)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient) BattleOrigin.Remove(NPC);
            return;
        }

        NPC.ai[0]++;
        NPC.timeLeft = 600;
        NPC.velocity = new Vector2(0f, MathF.Sin(Age * 0.07f + NPC.whoAmI) * 0.35f);

        // If left alive too long (16s), releases a blight spore pulse and heals boss slightly, rewarding prompt destruction
        if (Age > 0 && Age % 420 == 0 && Main.netMode != NetmodeID.MultiplayerClient && sys.BossNpc is { active: true } boss)
        {
            int heal = Math.Min((int)(boss.lifeMax * 0.015f), boss.lifeMax - boss.life);
            if (heal > 0)
            {
                boss.life += heal;
                boss.HealEffect(heal);
                boss.netUpdate = true;
            }
            foreach (Player pl in Main.ActivePlayers)
            {
                if (!pl.dead && !pl.ghost && pl.DistanceSQ(NPC.Center) < 420f * 420f)
                    sys.AddPlayerRot(pl, 10f);
            }
        }

        if (!Main.dedServ)
            Lighting.AddLight(NPC.Center, OrchardPalette.DangerAmber.ToVector3() * 0.65f);
    }

    public override void OnKill()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            OrchardSystem.Instance.OnHeartPodDestroyed(NPC.Center);
    }

    public override bool PreDraw(SpriteBatch sb, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ) return false;
        var sys = OrchardSystem.Instance;
        Vector2 c = NPC.Center;
        float beat = 0.5f + 0.5f * MathF.Sin(Age * 0.14f);
        float pulse = 1f + 0.08f * MathF.Sin(Age * 0.14f);
        float flash = BattleEffects.Flash;
        float glowK = 0.45f + 0.55f * flash;

        // 1. Sap tether vein to the Colossus (and upward to the sky greenhouse in Phase III+)
        if (!NPC.IsABestiaryIconDummy && sys.Active)
        {
            if (sys.BossNpc is { active: true } boss)
            {
                OrchardPx.WorldLine(sb, c, boss.Center, OrchardPalette.BlightMid * 0.44f, 4f);
                Vector2 bead = Vector2.Lerp(c, boss.Center, (Age % 48) / 48f);
                OrchardPx.WorldBox(sb, bead, 8f, 8f, OrchardPalette.DangerAmber);
            }
            if (sys.Phase >= 3)
            {
                Vector2 skyTop = c - new Vector2(0f, 380f);
                OrchardPx.WorldLine(sb, c, skyTop, OrchardPalette.GlassMid * 0.35f, 4f);
                Vector2 skyBead = Vector2.Lerp(c, skyTop, (Age % 54) / 54f);
                OrchardPx.WorldBox(sb, skyBead, 6f, 10f, OrchardPalette.BlightBright);
            }
        }

        // 2. Baked Thorned Pitcher-Calyx Heart Pod (organic high-priority silhouette!)
        if (OrchardPixelArt.EnsureBossReady() && OrchardPixelArt.HeartPodSkin != null)
        {
            Vector2 pScreen = OrchardPx.Snap2(c) - screenPos;
            Vector2 orig = new(OrchardPixelArt.HeartPodW, OrchardPixelArt.HeartPodH);
            float tilt = MathF.Sin(Age * 0.06f + NPC.whoAmI) * 0.07f;
            sb.Draw(OrchardPixelArt.HeartPodSkin, pScreen, null, Color.White, tilt, orig, pulse, SpriteEffects.None, 0f);
            if (OrchardPixelArt.HeartPodGlow != null)
            {
                sb.Draw(OrchardPixelArt.HeartPodGlow, pScreen, null,
                    OrchardPx.Additive(OrchardPalette.DangerAmber, (0.62f + 0.36f * beat) * glowK), tilt, orig, pulse, SpriteEffects.None, 0f);
                sb.Draw(OrchardPixelArt.HeartPodGlow, pScreen, null,
                    OrchardPx.Additive(OrchardPalette.DangerCore, 0.45f * beat * glowK), tilt, orig, pulse * 0.95f, SpriteEffects.None, 0f);
            }
        }

        // 3. Readable target ring + overhead HP bar
        if (!NPC.IsABestiaryIconDummy)
        {
            BattleEffects.Ring(c, 34f + MathF.Sin(Age * 0.1f) * 3f, OrchardPalette.DangerAmber * 0.74f, 2f, 16);
            if (NPC.life < NPC.lifeMax)
            {
                float ratio = MathHelper.Clamp(NPC.life / (float)Math.Max(1, NPC.lifeMax), 0f, 1f);
                ArsenalFx.PixelBar(c - new Vector2(0f, 42f), ratio, OrchardPalette.DangerAmber, OrchardPalette.MedicCyan, false, 22f);
            }
        }

        return false;
    }
}
