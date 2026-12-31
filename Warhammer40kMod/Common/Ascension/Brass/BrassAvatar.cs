using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Bestiary;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Counterplay;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Final Brass/Blood Domain Avatar: "Crucible of Brass".
/// Faceless colossal animated weapon-forge silhouette with articulated twin weapon arms,
/// hard phase clamps, adaptive dogpile DPS soft-cap, golden-sign counter-parry clashes,
/// falling chains, and zero-Begin/End world-space battlefield stage rendering.
/// </summary>
public sealed class BrassAvatar : ModNPC
{
    public override string Texture => "Warhammer40kMod/Common/Graphics/Brass";

    private const float Phase2Hp = 0.72f;
    private const float Phase3Hp = 0.45f;
    private const float Phase4Hp = 0.20f;

    // ai[0] = current BrassMove, ai[1] = move tick, ai[2] = move stage (0=reposition,1=windup,2=strike,3=recover,4=transition,5=stagger), ai[3] = sequence index
    private BrassMove Move
    {
        get => (BrassMove)(int)NPC.ai[0];
        set => NPC.ai[0] = (int)value;
    }
    private int MoveTick
    {
        get => (int)NPC.ai[1];
        set => NPC.ai[1] = value;
    }
    private int Stage
    {
        get => (int)NPC.ai[2];
        set => NPC.ai[2] = value;
    }
    private int Sequence
    {
        get => (int)NPC.ai[3];
        set => NPC.ai[3] = value;
    }

    private const int StageReposition = 0;
    private const int StageWindup = 1;
    private const int StageStrike = 2;
    private const int StageRecover = 3;
    private const int StageTransition = 4;
    private const int StageStagger = 5;

    private Vector2 _launchPos;
    private Vector2 _aimTarget;
    private int _staggerTicks;
    private int _clashWindowTicks;
    private int _recentDamage;
    private int _damageDecayTick;
    private int _dyingTicks;
    private bool _dyingStarted;
    private bool _dyingFinished;
    private int _phaseTier = 1; // 1..4
    private float _visualTilt;

    internal bool GoldenSignActive => _clashWindowTicks > 0 || (Stage == StageWindup && IsGoldenMove(Move));
    internal int StaggerTicks => _staggerTicks;
    private bool Authority => Main.netMode != NetmodeID.MultiplayerClient;
    private Player Target => (uint)NPC.target < Main.maxPlayers ? Main.player[NPC.target] : Main.player[0];

    private static bool IsGoldenMove(BrassMove m) =>
        m is BrassMove.ClashLunge or BrassMove.GoldenCleaverSweep or BrassMove.ExecutionerVolley;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;
        NPCID.Sets.TrailCacheLength[Type] = 8;
        NPCID.Sets.TrailingMode[Type] = 0;
        NPCID.Sets.BossBestiaryPriority.Add(Type);
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.Confused] = true;
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.OnFire] = true;
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.Bleeding] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = 96;
        NPC.height = 128;
        NPC.lifeMax = 72000;
        NPC.defense = 34;
        NPC.damage = 74;
        NPC.knockBackResist = 0f;
        NPC.value = Item.buyPrice(gold: 25);
        NPC.aiStyle = -1;
        NPC.boss = true;
        NPC.noGravity = true;
        NPC.noTileCollide = false;
        NPC.lavaImmune = true;
        NPC.netAlways = true;
        NPC.npcSlots = 12f;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
        if (!Main.dedServ)
            Music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/LastLight");
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry entry)
    {
        entry.Info.Add(BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Surface);
        entry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.Warhammer40kMod.Bestiary.BrassAvatar"));
    }

    public override void OnSpawn(IEntitySource source)
    {
        if (Main.netMode != NetmodeID.Server || Main.expertMode) return;
        int count = 0;
        foreach (Player p in Main.ActivePlayers)
            if (!p.dead && !p.ghost && p.DistanceSQ(NPC.Center) <= BrassExpedition.ArenaRadius * BrassExpedition.ArenaRadius)
                count++;
        if (count < 2) return;
        float factor = 1f + Math.Min(3, count - 1) * 0.48f + Math.Clamp(count - 4, 0, 4) * 0.16f;
        NPC.life = NPC.lifeMax = (int)MathF.Round(NPC.lifeMax * factor);
        NPC.netUpdate = true;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        NPC.lifeMax = (int)(NPC.lifeMax * 0.78f * balance * bossAdjustment);
        NPC.damage = (int)(NPC.damage * 0.80f);
    }

    public override bool CheckActive() => false;

    public override void SendExtraAI(BinaryWriter w)
    {
        w.Write(NPC.lifeMax);
        w.Write(NPC.life);
        w.Write(_launchPos.X);
        w.Write(_launchPos.Y);
        w.Write(_aimTarget.X);
        w.Write(_aimTarget.Y);
        w.Write((byte)_phaseTier);
        w.Write((ushort)Math.Clamp(_staggerTicks, 0, ushort.MaxValue));
        w.Write((ushort)Math.Clamp(_clashWindowTicks, 0, ushort.MaxValue));
        w.Write(_dyingStarted);
        w.Write((ushort)Math.Clamp(_dyingTicks, 0, ushort.MaxValue));
    }

    public override void ReceiveExtraAI(BinaryReader r)
    {
        NPC.lifeMax = r.ReadInt32();
        NPC.life = r.ReadInt32();
        _launchPos = new Vector2(r.ReadSingle(), r.ReadSingle());
        _aimTarget = new Vector2(r.ReadSingle(), r.ReadSingle());
        _phaseTier = r.ReadByte();
        _staggerTicks = r.ReadUInt16();
        _clashWindowTicks = r.ReadUInt16();
        _dyingStarted = r.ReadBoolean();
        _dyingTicks = r.ReadUInt16();
    }

    internal void TriggerClashStagger(bool shortStagger = false)
    {
        if (!Authority || _dyingStarted || Stage == StageTransition) return;
        _staggerTicks = Math.Max(_staggerTicks, shortStagger ? 120 : 185);
        _clashWindowTicks = 0;
        Stage = StageStagger;
        MoveTick = 0;
        NPC.velocity = new Vector2(-NPC.direction * 6.5f, -2.5f);
        NPC.netUpdate = true;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
    {
        cooldownSlot = ImmunityCooldownID.Bosses;
        var exp = BrassExpedition.Instance;
        if (!exp.Active || exp.State.Phase is BrassPhase.Intro or BrassPhase.Defeat or BrassPhase.Restoring)
            return false;
        if (Stage is StageTransition or StageStagger || _dyingStarted)
            return false;

        // During a Golden-Sign Clash Lunge, players actively clashing/parrying intercept cleanly!
        if (_clashWindowTicks > 0)
        {
            var bp = target.GetModPlayer<BrassPlayer>();
            if (bp.CanClash)
                return false;
        }
        return true;
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        var exp = BrassExpedition.Instance;
        bool staggered = _staggerTicks > 0;
        bool guardBroken = exp.State.GuardBrokenTicks > 0;

        if (staggered || guardBroken)
        {
            modifiers.FinalDamage *= staggered && guardBroken ? 1.55f : 1.35f;
        }

        else if (_phaseTier==4)
        {
            // Iron guard holds until the Allied Gunline or a deflection breaks it.
            modifiers.FinalDamage *= 0.58f;
        }

        // Adaptive dogpile DPS soft-cap preserves all 4 phase beats & readability against high-DPS squads,
        // while lifting dramatically during Clash Stagger & Phase IV Allied Broadside breaks.
        float budgetPerSec = NPC.lifeMax * (staggered || guardBroken ? 0.069f : 0.031f);
        if (_recentDamage > budgetPerSec)
        {
            float excess = (_recentDamage - budgetPerSec) / MathF.Max(1f, budgetPerSec);
            float scale = 1f / (1f + excess * 1.85f);
            modifiers.FinalDamage *= MathHelper.Clamp(scale, 0.13f, 1f);
        }

        // Clamp single-hit damage so no burst can skip a phase transition threshold!
        int floorLife = GetPhaseFloorLife();
        if (floorLife>1) modifiers.SetMaxDamage(Math.Max(1,NPC.life-floorLife));
    }

    // Multiple deflections or lingering damage can land after a threshold was
    // crossed in the same tick. Protect the *incoming* phase until its first
    // attack, including against scripted strikes that bypass ordinary hits.
    private int GetPhaseFloorLife() => (Stage==StageTransition ? _phaseTier-1 : _phaseTier) switch
    {
        1 => (int)(NPC.lifeMax * Phase2Hp),
        2 => (int)(NPC.lifeMax * Phase3Hp),
        3 => (int)(NPC.lifeMax * Phase4Hp),
        _ => 1
    };

    public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone)
    {
        _recentDamage += damageDone;
        if (item.DamageType.CountsAsClass(DamageClass.Melee)) TryNaturalMeleeClash(player);
    }

    public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone)
    {
        _recentDamage += damageDone;
        if (projectile.DamageType.CountsAsClass(DamageClass.Melee) &&
            projectile.owner is >= 0 and < Main.maxPlayers && Main.player[projectile.owner] is { active: true } owner
            && owner.DistanceSQ(NPC.Center) <= 180f * 180f)
        {
            TryNaturalMeleeClash(owner);
        }
    }

    private void TryNaturalMeleeClash(Player player)
    {
        if (!Authority || NPC.dontTakeDamage || _clashWindowTicks <= 0 || _dyingStarted) return;
        if (player is not { active: true, dead: false }) return;

        // Successful natural melee/close clash counter!
        _clashWindowTicks = 0;
        Vector2 clashSpot = Vector2.Lerp(player.Center, NPC.Center, 0.5f);
        int counterDmg = Math.Max(380, NPC.lifeMax / 42);
        var counterHit = NPC.CalculateHitInfo(counterDmg, Math.Sign(NPC.Center.X - player.Center.X), crit: true, knockBack: 0f);
        NPC.StrikeNPC(counterHit, noPlayerInteraction: true);
        if (Main.netMode == NetmodeID.Server) NetMessage.SendStrikeNPC(NPC, counterHit);
        BrassExpedition.Instance.NotifyClashDeflected(player, clashSpot, bonusGunlineCharge: 38, staggerBoss: true);
    }

    public override bool CheckDead()
    {
        if (_dyingFinished) return true;
        int protectedLife=GetPhaseFloorLife();
        if (protectedLife>1 && !_dyingStarted)
        {
            NPC.life=protectedLife;
            if (Authority) NPC.netUpdate=true;
            return false;
        }
        if (!Authority) return false;

        if (!_dyingStarted)
        {
            _dyingStarted = true;
            _dyingTicks = 0;
            NPC.life = 1;
            NPC.dontTakeDamage = true;
            NPC.velocity *= 0.2f;
            NPC.netUpdate = true;
            BrassExpedition.Instance.OnBossDefeatStarted();
        }
        else
        {
            NPC.life = 1;
        }
        return false;
    }

    public override void AI()
    {
        var exp = BrassExpedition.Instance;
        if (!exp.Active)
        {
            if (Authority) NPC.active = false;
            return;
        }

        NPC.timeLeft = 900;

        // Keep roughly one second of damage history (six ticks per update).
        if (++_damageDecayTick >= 6)
        {
            _damageDecayTick = 0;
            _recentDamage = (int)(_recentDamage * 0.90f);
        }

        if (_clashWindowTicks > 0) _clashWindowTicks--;

        // Defense reflects stagger & Phase IV Iron Guard vs Broadside breach
        NPC.defense = _staggerTicks > 0 ? 18
            : _phaseTier >= 4 && exp.State.GuardBrokenTicks == 0 ? 48
            : _phaseTier >= 4 ? 16
            : 34;

        // --- Staged Defeat Sequence (3.5s) ---
        if (_dyingStarted || exp.State.Phase == BrassPhase.Defeat)
        {
            RunDefeatAI(exp);
            return;
        }

        // --- Staged Playable Entrance (Intro) ---
        if (exp.State.Phase == BrassPhase.Intro)
        {
            RunIntroAI(exp);
            return;
        }

        // Target acquisition
        if (Stage is StageReposition or StageTransition or StageStagger || !NPC.HasValidTarget)
            NPC.TargetClosest(false);
        if (!NPC.HasValidTarget)
        {
            NPC.velocity *= 0.92f;
            return;
        }

        if (Authority) NPC.life=Math.Max(NPC.life,GetPhaseFloorLife());

        // Check phase threshold transitions (server authoritative)
        if (Authority && Stage != StageTransition)
        {
            float hp = NPC.life / (float)Math.Max(1, NPC.lifeMax);
            if (_phaseTier == 1 && hp <= Phase2Hp + 0.002f)
                StartPhaseTransition(2, BrassPhase.Phase2Shatter);
            else if (_phaseTier == 2 && hp <= Phase3Hp + 0.002f)
                StartPhaseTransition(3, BrassPhase.Phase3SkyEngine);
            else if (_phaseTier == 3 && hp <= Phase4Hp + 0.002f)
                StartPhaseTransition(4, BrassPhase.Phase4FinalStand);
        }

        NPC.dontTakeDamage = Stage == StageTransition;
        MoveTick++;

        // Active server clash interception during Golden-Sign Clash Lunge
        if (Authority && _clashWindowTicks > 0)
            CheckProximityClashIntercept();

        // Update state machine
        switch (Stage)
        {
            case StageTransition:
                RunTransitionAI(exp);
                break;

            case StageStagger:
                RunStaggerAI();
                break;

            case StageReposition:
                RunRepositionAI(exp);
                break;

            case StageWindup:
                RunWindupAI();
                break;

            case StageStrike:
                RunStrikeAI(exp);
                break;

            default:
                RunRecoverAI();
                break;
        }

        _visualTilt = MathHelper.Lerp(_visualTilt, MathHelper.Clamp(NPC.velocity.X * 0.018f, -0.26f, 0.26f), 0.18f);

        if (!Main.dedServ)
        {
            float glow = GoldenSignActive ? 1.15f : 0.70f;
            Color light = GoldenSignActive ? BrassPalette.ParryGold : BrassPalette.SlagOrange;
            Lighting.AddLight(NPC.Center, light.ToVector3() * (glow * BattleEffects.Flash));
        }
    }

    private void RunIntroAI(BrassExpedition exp)
    {
        if (!NPC.HasValidTarget) NPC.TargetClosest(false);
        NPC.dontTakeDamage = true;
        int t = exp.State.PhaseTick;
        Vector2 hoverPos = exp.State.Center + new Vector2(0f, MathHelper.Lerp(-360f, -150f, MathHelper.Clamp((t - 180f) / 280f, 0f, 1f)));
        NPC.Center = BossTerrain.Reachable(NPC, Vector2.Lerp(NPC.Center, hoverPos, 0.08f));
        NPC.velocity = Vector2.Zero;
        NPC.direction = NPC.spriteDirection = Target.Center.X < NPC.Center.X ? -1 : 1;

        if (!Main.dedServ && t is 180 or 320 or 440)
        {
            BattleEffects.Play("Hammer", NPC.Center, 0.72f, -0.2f + (t - 180) * 0.001f, 2);
            BattleEffects.Burst(NPC.Center, BrassPalette.SlagOrange, 16, 6f);
            BattleEffects.Kick(NPC.Center, 4f, 1400f);
        }
    }

    private void RunDefeatAI(BrassExpedition exp)
    {
        NPC.dontTakeDamage = true;
        NPC.velocity *= 0.88f;
        _dyingTicks++;

        if (!Main.dedServ && _dyingTicks % 14 == 0)
        {
            Vector2 burstAt = NPC.Center + Main.rand.NextVector2Circular(52f, 58f);
            BattleEffects.Play("Split", burstAt, 0.56f, Main.rand.NextFloat(-0.25f, 0.20f), 2);
            BattleEffects.Burst(burstAt, _dyingTicks > 130 ? BrassPalette.ParryGold : BrassPalette.SlagOrange, 12, 5.5f);
            EngineEffects.SpawnDebris(burstAt, 6, 3f, 8f, BrassPalette.IronMid, BrassPalette.BrassLight, -4f);
        }

        if (Authority && _dyingTicks >= BrassExpedition.DefeatDuration)
        {
            _dyingFinished = true;
            Vector2 deathPos = NPC.Center;
            exp.OnBossDefeatFinished(deathPos);
            NPC.dontTakeDamage = false;
            NPC.life = 0;
            NPC.checkDead();
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
        }
    }

    private void StartPhaseTransition(int nextTier, BrassPhase nextPhase)
    {
        _phaseTier = nextTier;
        _staggerTicks = 0;
        _clashWindowTicks = 0;
        Stage = StageTransition;
        MoveTick = 0;
        NPC.velocity *= 0.25f;
        NPC.netUpdate = true;
        BrassExpedition.Instance.OnBossPhaseReached(nextPhase);
    }

    private void RunTransitionAI(BrassExpedition exp)
    {
        Vector2 anchor = exp.State.Center + new Vector2(0f, _phaseTier == 4 ? -210f : -165f);
        NPC.velocity = Vector2.Lerp(NPC.velocity, (anchor - NPC.Center) * 0.08f, 0.14f);

        int dur = _phaseTier == 2 ? 150 : 175;
        if (!Main.dedServ && MoveTick % 24 == 12)
        {
            BattleEffects.Burst(NPC.Center, _phaseTier >= 4 ? BrassPalette.ParryGold : BrassPalette.BloodBright, 16, 7f);
            EngineEffects.SpawnShockwave(NPC.Center, 18f, 180f, BrassPalette.BrassMid, BrassPalette.ParryGold, 18, grounded: false);
        }

        if (Authority && MoveTick >= dur)
        {
            Stage = StageReposition;
            MoveTick = 0;
            NPC.netUpdate = true;
        }
    }

    private void RunStaggerAI()
    {
        NPC.velocity *= 0.90f;
        if (_staggerTicks > 0) _staggerTicks--;

        if (!Main.dedServ && _staggerTicks % 18 == 0)
            BattleEffects.Sparks(NPC.Center, DustID.GoldFlame, 4, 3.8f, 1.1f);

        if (Authority && _staggerTicks <= 0)
        {
            Stage = StageReposition;
            MoveTick = 0;
            NPC.netUpdate = true;
        }
    }

    private void RunRepositionAI(BrassExpedition exp)
    {
        Player t = Target;
        int side = NPC.Center.X < t.Center.X ? -1 : 1;
        NPC.direction = NPC.spriteDirection = -side;

        Vector2 desired = t.Center + new Vector2(side * 320f, _phaseTier >= 3 ? -155f : -110f);
        desired.X = MathHelper.Clamp(desired.X, exp.State.Center.X - 680f, exp.State.Center.X + 680f);
        desired.Y = MathHelper.Clamp(desired.Y, exp.State.Center.Y - 420f, exp.State.Center.Y - 64f);

        float topSpeed = 10.5f + _phaseTier * 1.4f;
        Vector2 delta = desired - NPC.Center;
        Vector2 targetVel = delta.SafeNormalize(Vector2.Zero) * MathF.Min(topSpeed, delta.Length() * 0.08f);
        NPC.velocity = Vector2.Lerp(NPC.velocity, targetVel, 0.14f);

        int rest = _phaseTier switch { 4 => 34, 3 => 40, 2 => 44, _ => 50 };
        if (!Main.expertMode) rest += 8;

        if (Authority && MoveTick >= rest)
            ChooseNextMove(exp);
    }

    private void ChooseNextMove(BrassExpedition exp)
    {
        BrassMove next = _phaseTier switch
        {
            1 => (Sequence % 4) switch
            {
                0 => BrassMove.CrossSlash,
                1 => BrassMove.ClashLunge,
                2 => BrassMove.AnvilDrop,
                _ => BrassMove.ChainBarrage
            },
            2 => (Sequence % 5) switch
            {
                0 => BrassMove.GoldenCleaverSweep,
                1 => BrassMove.ChainBarrage,
                2 => BrassMove.CrossSlash,
                3 => BrassMove.ClashLunge,
                _ => BrassMove.AnvilDrop
            },
            3 => (Sequence % 5) switch
            {
                0 => BrassMove.SkySyncCut,
                1 => BrassMove.ClashLunge,
                2 => BrassMove.ChainBarrage,
                3 => BrassMove.GoldenCleaverSweep,
                _ => BrassMove.CrossSlash
            },
            _ => (Sequence % 4) switch
            {
                0 => BrassMove.ExecutionerVolley,
                1 => BrassMove.ClashLunge,
                2 => BrassMove.ChainBarrage,
                _ => BrassMove.GoldenCleaverSweep
            }
        };

        Sequence++;
        Move = next;
        Stage = StageWindup;
        MoveTick = 0;
        _launchPos = NPC.Center;
        _aimTarget = ComputeAimPoint(next, exp);
        NPC.velocity *= 0.25f;
        NPC.direction = NPC.spriteDirection = _aimTarget.X < NPC.Center.X ? -1 : 1;
        NPC.netUpdate = true;

        if (!Main.dedServ)
        {
            if (IsGoldenMove(next))
            {
                BattleEffects.Play("Ready", NPC.Center, 0.80f, 0.22f, 2);
                BattleEffects.Play("Lock", NPC.Center, 0.68f, 0.10f, 2);
            }
            else
            {
                BattleEffects.Play("Overload", NPC.Center, 0.56f, -0.10f, 2);
            }
        }
    }

    private Vector2 ComputeAimPoint(BrassMove m, BrassExpedition exp)
    {
        Player t = Target;
        if (m == BrassMove.AnvilDrop)
            return new Vector2(MathHelper.Clamp(t.Center.X + t.velocity.X * 14f, exp.State.Center.X - 580f, exp.State.Center.X + 580f),
                exp.State.Center.Y - 64f);
        return t.Center + t.velocity * (m == BrassMove.ClashLunge ? 10f : 12f);
    }

    private int GetWindupTicks(BrassMove m)
    {
        int baseTicks = m switch
        {
            BrassMove.ClashLunge => 42,
            BrassMove.GoldenCleaverSweep => 46,
            BrassMove.ExecutionerVolley => 44,
            BrassMove.AnvilDrop => 44,
            BrassMove.ChainBarrage => 38,
            _ => 36
        };
        if (_phaseTier >= 3) baseTicks -= 4;
        if (!Main.expertMode) baseTicks += 6;
        return baseTicks;
    }

    private int GetStrikeTicks(BrassMove m) => m switch
    {
        BrassMove.CrossSlash => 54,
        BrassMove.ClashLunge => 38,
        BrassMove.AnvilDrop => 50,
        BrassMove.ChainBarrage => 48,
        BrassMove.GoldenCleaverSweep => 52,
        BrassMove.SkySyncCut => 58,
        BrassMove.ExecutionerVolley => 52,
        _ => 40
    };

    private void RunWindupAI()
    {
        NPC.velocity *= 0.84f;
        int windup = GetWindupTicks(Move);

        // Keep aim tracking gently for first half of windup, then lock crisply so players can dodge/parry reliably!
        if (MoveTick < windup / 2)
        {
            _aimTarget = Vector2.Lerp(_aimTarget, Target.Center + Target.velocity * 8f, 0.15f);
            NPC.direction = NPC.spriteDirection = _aimTarget.X < NPC.Center.X ? -1 : 1;
        }

        if (Move == BrassMove.AnvilDrop)
        {
            Vector2 apex = new(_aimTarget.X, BrassExpedition.Instance.State.Center.Y - 300f);
            NPC.Center = BossTerrain.Reachable(NPC, Vector2.Lerp(NPC.Center, apex, 0.14f));
        }

        // Open early parry window slightly before Clash Lunge launch for crisp responsiveness
        if (Move == BrassMove.ClashLunge && MoveTick >= windup - 8)
            _clashWindowTicks = Math.Max(_clashWindowTicks, 12);

        if (Authority && MoveTick >= windup)
        {
            _launchPos = NPC.Center;
            Stage = StageStrike;
            MoveTick = 0;
            if (Move == BrassMove.ClashLunge)
                _clashWindowTicks = Main.expertMode ? 32 : 38;
            NPC.netUpdate = true;
        }
    }

    private void RunStrikeAI(BrassExpedition exp)
    {
        int projDmg = Main.masterMode ? 44 : Main.expertMode ? 38 : 30;
        Vector2 dir = (_aimTarget - _launchPos).SafeNormalize(Vector2.UnitX * NPC.direction);

        switch (Move)
        {
            case BrassMove.CrossSlash:
                if (MoveTick == 1)
                {
                    BattleEffects.Play("Rush", NPC.Center, 0.82f, -0.05f, 2);
                    BattleEffects.Play("Cleave", NPC.Center, 0.78f, -0.10f, 2);
                }
                if (MoveTick <= 22)
                {
                    NPC.velocity = dir * (21f + _phaseTier * 1.4f);
                    if (Authority && MoveTick % 7 == 0)
                    {
                        Vector2 perp = new(-dir.Y, dir.X);
                        SpawnSlag(NPC.Center, perp * 5.2f, projDmg, 0f);
                        SpawnSlag(NPC.Center, -perp * 5.2f, projDmg, 0f);
                    }
                }
                else if (MoveTick == 26)
                {
                    // Reverse cut back toward player
                    _launchPos = NPC.Center;
                    _aimTarget = Target.Center;
                    dir = (_aimTarget - _launchPos).SafeNormalize(Vector2.UnitX * -NPC.direction);
                    NPC.velocity = dir * (19f + _phaseTier * 1.2f);
                    BattleEffects.Play("Cleave", NPC.Center, 0.76f, 0.12f, 2);
                }
                else if (MoveTick > 44)
                {
                    NPC.velocity *= 0.84f;
                }
                break;

            case BrassMove.ClashLunge:
                if (MoveTick == 1)
                {
                    BattleEffects.Play("Rush", NPC.Center, 0.88f, 0.16f, 2);
                    if (Authority)
                    {
                        // Also fires a Golden-Sign Deflectable Cleaver ahead of the lunge!
                        Projectile.NewProjectile(
                            NPC.GetSource_FromAI(),
                            NPC.Center + dir * 28f,
                            dir * 12.2f,
                            ModContent.ProjectileType<BrassDeflectableProj>(),
                            projDmg + 4,
                            0f,
                            Main.myPlayer,
                            0f, // cleaver wave
                            NPC.whoAmI
                        );
                    }
                }
                if (MoveTick <= 26)
                    NPC.velocity = dir * (18.5f + _phaseTier * 1.1f);
                else
                    NPC.velocity *= 0.82f;
                break;

            case BrassMove.AnvilDrop:
                if (MoveTick <= 16)
                {
                    // Stop on the first ledge, even when it is above the arena baseline.
                    float remaining = Math.Max(0f, exp.State.Center.Y - NPC.Bottom.Y);
                    NPC.velocity = BossTerrain.Travel(NPC, new Vector2(0f, Math.Min(26f, remaining)));
                    if (remaining <= 26f || NPC.velocity.Y < 26f)
                    {
                        NPC.position += NPC.velocity;
                        NPC.velocity = Vector2.Zero;
                        MoveTick = 17;
                        TriggerAnvilImpact(projDmg);
                    }
                }
                else if (MoveTick == 17)
                {
                    NPC.velocity = Vector2.Zero;
                    TriggerAnvilImpact(projDmg);
                }
                else
                {
                    NPC.velocity *= 0.86f;
                }
                break;

            case BrassMove.ChainBarrage:
                NPC.velocity *= 0.90f;
                if (Authority && MoveTick is 4 or 16 or 28 or 40)
                {
                    int idx = (MoveTick - 4) / 12;
                    int maxChains = _phaseTier == 1 ? 2 : _phaseTier == 2 ? 3 : 4;
                    if (idx < maxChains)
                    {
                        float offset = (idx - (maxChains - 1) * 0.5f) * 210f + Main.rand.NextFloat(-36f, 36f);
                        float x = MathHelper.Clamp(Target.Center.X + offset, exp.State.Center.X - 660f, exp.State.Center.X + 660f);
                        Projectile.NewProjectile(
                            NPC.GetSource_FromAI(),
                            new Vector2(x, exp.State.Center.Y),
                            Vector2.Zero,
                            ModContent.ProjectileType<BrassChainProj>(),
                            projDmg + 4,
                            0f,
                            Main.myPlayer,
                            exp.State.Center.Y,
                            _phaseTier >= 2 ? 1f : 0f // Phase II+ chains anchor briefly as breakable hazards
                        );
                    }
                }
                break;

            case BrassMove.GoldenCleaverSweep:
                NPC.velocity = Vector2.Lerp(NPC.velocity, dir * 5.5f, 0.12f);
                if (Authority && MoveTick is 6 or 24 or 42)
                {
                    bool golden = MoveTick != 24;
                    Vector2 aim = (Target.Center - NPC.Center).SafeNormalize(Vector2.UnitX * NPC.direction);
                    if (golden)
                    {
                        Projectile.NewProjectile(
                            NPC.GetSource_FromAI(),
                            NPC.Center + aim * 24f,
                            aim * 11.4f,
                            ModContent.ProjectileType<BrassDeflectableProj>(),
                            projDmg + 4,
                            0f,
                            Main.myPlayer,
                            0f,
                            NPC.whoAmI
                        );
                    }
                    else
                    {
                        for (int k = -1; k <= 1; k++)
                            SpawnSlag(NPC.Center, aim.RotatedBy(k * 0.24f) * 10.5f, projDmg, 0f);
                    }
                    BattleEffects.Play("Cleave", NPC.Center, 0.78f, golden ? 0.18f : -0.12f, 2);
                }
                break;

            case BrassMove.SkySyncCut:
                if (MoveTick == 1)
                    BattleEffects.Play("Rush", NPC.Center, 0.85f, -0.15f, 2);
                if (MoveTick <= 24)
                {
                    NPC.velocity = dir * 23f;
                    if (Authority && MoveTick is 8 or 18)
                        SpawnSlag(NPC.Center, (Target.Center - NPC.Center).SafeNormalize(Vector2.UnitY) * 9.5f, projDmg, 0f);
                }
                else
                {
                    NPC.velocity *= 0.85f;
                    if (Authority && MoveTick == 36)
                    {
                        Vector2 aim = (Target.Center - NPC.Center).SafeNormalize(Vector2.UnitX * NPC.direction);
                        Projectile.NewProjectile(
                            NPC.GetSource_FromAI(),
                            NPC.Center,
                            aim * 11.8f,
                            ModContent.ProjectileType<BrassDeflectableProj>(),
                            projDmg + 4,
                            0f,
                            Main.myPlayer,
                            1f,
                            NPC.whoAmI
                        );
                    }
                }
                break;

            case BrassMove.ExecutionerVolley:
                NPC.velocity *= 0.88f;
                if (Authority && MoveTick is 8 or 28)
                {
                    // Aims a Golden-Sign Executioner Cleaver at the player AND toward the Allied Gunline flank!
                    Vector2 toPlayer = (Target.Center - NPC.Center).SafeNormalize(Vector2.UnitX * NPC.direction);
                    Projectile.NewProjectile(
                        NPC.GetSource_FromAI(),
                        NPC.Center + toPlayer * 24f,
                        toPlayer * 11.8f,
                        ModContent.ProjectileType<BrassDeflectableProj>(),
                        projDmg + 6,
                        0f,
                        Main.myPlayer,
                        0f,
                        NPC.whoAmI
                    );
                    int flankSide = MoveTick == 8 ? -1 : 1;
                    Vector2 flankPos = new(exp.State.Center.X + flankSide * BrassExpedition.GunlineFlankOffset, exp.State.Center.Y - 24f);
                    Vector2 toFlank = (flankPos - NPC.Center).SafeNormalize(Vector2.UnitX * flankSide);
                    SpawnSlag(NPC.Center, toFlank * 10.5f, projDmg, 0f);
                    BattleEffects.Play("Cleave", NPC.Center, 0.82f, 0.14f, 2);
                }
                break;
        }

        if (Authority && MoveTick >= GetStrikeTicks(Move))
        {
            Stage = StageRecover;
            MoveTick = 0;
            NPC.velocity *= 0.45f;
            NPC.netUpdate = true;
        }
    }

    private void TriggerAnvilImpact(int projDmg)
    {
        if (!Main.dedServ)
        {
            BattleEffects.Play("Hammer", NPC.Bottom, 0.96f, -0.22f, 2);
            BattleEffects.Play("Landing", NPC.Bottom, 0.88f, -0.18f, 2);
            BattleEffects.Kick(NPC.Bottom, 8.5f, 1600f);
            EngineEffects.SpawnShockwave(NPC.Bottom, 18f, 220f, BrassPalette.SlagOrange, BrassPalette.ParryGold, 22, grounded: true);
            EngineEffects.SpawnDebris(NPC.Bottom, 16, 4f, 10f, BrassPalette.IronMid, BrassPalette.SlagOrange, -6f);
        }

        if (Authority)
        {
            for (int side = -1; side <= 1; side += 2)
                SpawnSlag(NPC.Bottom - Vector2.UnitY * 14f, new Vector2(side * 10.5f, 0f), projDmg + 4, 2f);
        }
    }

    private void SpawnSlag(Vector2 origin, Vector2 velocity, int damage, float kind)
    {
        if (!Authority) return;
        Projectile.NewProjectile(NPC.GetSource_FromAI(), origin, velocity,
            ModContent.ProjectileType<BrassSlagProj>(), damage, 0f, Main.myPlayer, kind);
    }

    private void RunRecoverAI()
    {
        NPC.velocity *= 0.88f;
        int dur = _phaseTier >= 3 ? 16 : 24;
        if (Authority && MoveTick >= dur)
        {
            Stage = StageReposition;
            MoveTick = 0;
            NPC.netUpdate = true;
        }
    }

    private void CheckProximityClashIntercept()
    {
        foreach (Player p in Main.ActivePlayers)
        {
            if (p.dead || p.ghost) continue;
            if (p.DistanceSQ(NPC.Center) > 128f * 128f) continue;

            if (!p.GetModPlayer<BrassPlayer>().CanClash) continue;

            TryNaturalMeleeClash(p);
            return;
        }
    }

    // =========================================================================
    // Zero-Begin/End World-Space Stage + Articulated Boss Silhouette Renderer
    // =========================================================================
    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (NPC.IsABestiaryIconDummy)
        {
            DrawAvatarBody(spriteBatch, screenPos, drawColor, NPC.Center, 1, 0f, 1f, 0f, false, false, false, 0f);
            return false;
        }

        var exp = BrassExpedition.Instance;
        if (exp.Active)
            DrawWorldArenaStage(spriteBatch, exp.State);

        // Telegraph overlays
        if (Stage == StageWindup && exp.Active && exp.State.Phase is >= BrassPhase.Phase1Duel and <= BrassPhase.Phase4FinalStand)
            DrawMoveTelegraph(spriteBatch);

        // Silhouette-accurate motion afterimages during high-speed clashes
        if (Stage == StageStrike && Move is BrassMove.CrossSlash or BrassMove.ClashLunge or BrassMove.SkySyncCut)
        {
            float flash = BattleEffects.Flash;
            bool hasSprites = BrassEngraving.EnsureLoaded();
            SpriteEffects dirFx = NPC.direction < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            for (int i = NPC.oldPos.Length - 1; i >= 1; i -= 2)
            {
                if (NPC.oldPos[i] == Vector2.Zero) continue;
                float a = (1f - i / (float)NPC.oldPos.Length) * 0.30f * flash;
                Vector2 ghostWorld = NPC.oldPos[i] + NPC.Size * 0.5f;
                Color ghostCol = (Move == BrassMove.ClashLunge ? BrassPalette.ParryGold : BrassPalette.BloodBright) * a;
                if (hasSprites && BrassEngraving.AvatarTorso.Valid && BrassEngraving.AvatarHelm.Valid)
                {
                    Vector2 gPos = BrassDraw.Snap2(ghostWorld) - screenPos;
                    spriteBatch.Draw(BrassEngraving.AvatarTorso.Albedo, gPos + RotateOffset(0f, -4f, _visualTilt), null,
                        ghostCol, _visualTilt, BrassEngraving.AvatarTorso.Pivot(25f, 21f), 1f, dirFx, 0f);
                    spriteBatch.Draw(BrassEngraving.AvatarHelm.Albedo, gPos + RotateOffset(NPC.direction * 2f, -32f, _visualTilt), null,
                        ghostCol, _visualTilt, BrassEngraving.AvatarHelm.Pivot(15f, 24f), 1f, dirFx, 0f);
                }
                else
                {
                    BrassDraw.RectWorld(spriteBatch, ghostWorld, 62f, 98f, ghostCol, _visualTilt);
                }
            }
        }

        // Intro forging crucible beam
        float bodyAlpha = 1f;
        if (exp.Active && exp.State.Phase == BrassPhase.Intro)
        {
            float forgeT = MathHelper.Clamp((exp.State.PhaseTick - 140f) / 180f, 0f, 1f);
            bodyAlpha = forgeT;
            DrawIntroCrucibleColumn(spriteBatch, exp.State.PhaseTick);
        }

        // Defeat shatter alpha
        float crackFrac = 0f;
        if (_dyingStarted || (exp.Active && exp.State.Phase == BrassPhase.Defeat))
        {
            crackFrac = MathHelper.Clamp(_dyingTicks / (float)BrassExpedition.DefeatDuration, 0f, 1f);
            bodyAlpha = 1f - MathHelper.Clamp((crackFrac - 0.72f) / 0.28f, 0f, 1f);
        }

        if (bodyAlpha > 0.02f)
        {
            float windupFrac = Stage == StageWindup ? MathHelper.Clamp(MoveTick / (float)Math.Max(1, GetWindupTicks(Move)), 0f, 1f) : 0f;
            bool striking = Stage == StageStrike;
            bool staggered = Stage == StageStagger || _staggerTicks > 0;
            bool golden = GoldenSignActive;
            DrawAvatarBody(spriteBatch, screenPos, drawColor, NPC.Center, NPC.direction, _visualTilt, bodyAlpha, windupFrac, striking, staggered, golden, crackFrac);
        }

        // Golden-Sign Parry Glint right on the weapon core during counter windows!
        if (GoldenSignActive && !exp.State.Ending)
        {
            float pulse = 0.7f + 0.3f * MathF.Sin((float)(Main.GameUpdateCount % 3600) * 0.35f);
            Vector2 glintPos = NPC.Center + new Vector2(NPC.direction * 38f, -18f);
            BrassDraw.DrawParryGlint(spriteBatch, glintPos, 30f, pulse, (Main.GameUpdateCount % 3600) * 0.06f);
        }

        return false;
    }

    private static void DrawIntroCrucibleColumn(SpriteBatch sb, int tick)
    {
        float k = MathF.Sin(MathHelper.Clamp(tick / (float)BrassExpedition.IntroDuration, 0f, 1f) * MathHelper.Pi);
        if (k <= 0.04f) return;
        Vector2 c = BrassExpedition.Instance.State.Center;
        float w = MathHelper.Lerp(12f, 82f, k);
        Vector2 top = c - new Vector2(0f, 920f);
        BrassDraw.LineWorld(sb, top, c, w + 18f, BrassDraw.Additive(BrassPalette.BloodBright, 0.24f * k * BattleEffects.Flash));
        BrassDraw.LineWorld(sb, top, c, w * 0.55f, BrassPalette.SlagOrange * (0.55f * k));
        BrassDraw.LineWorld(sb, top, c, MathF.Max(4f, w * 0.20f), BrassPalette.ParryCore * (0.75f * k * BattleEffects.Flash));
    }

    private void DrawMoveTelegraph(SpriteBatch sb)
    {
        float frac = MathHelper.Clamp(MoveTick / (float)Math.Max(1, GetWindupTicks(Move)), 0f, 1f);
        bool golden = IsGoldenMove(Move);
        Color accent = golden ? BrassPalette.ParryGold : BrassPalette.BloodBright;
        Vector2 dir = (_aimTarget - NPC.Center).SafeNormalize(Vector2.UnitX * NPC.direction);

        if (Move is BrassMove.CrossSlash or BrassMove.ClashLunge or BrassMove.SkySyncCut)
        {
            float dist = Move == BrassMove.ClashLunge ? 480f : 560f;
            Vector2 end = NPC.Center + dir * dist;
            BrassDraw.LineWorld(sb, NPC.Center, end, 44f, accent * (0.10f + 0.12f * frac));
            BrassDraw.LineWorld(sb, NPC.Center, end, 4f, BrassPalette.Ink * 0.85f);
            BrassDraw.LineWorld(sb, NPC.Center, end, 2f, accent * 0.92f);
        }
        else if (Move == BrassMove.AnvilDrop)
        {
            Vector2 ground = new(_aimTarget.X, BrassExpedition.Instance.State.Center.Y);
            BrassDraw.LineWorld(sb, ground - new Vector2(96f, 4f), ground + new Vector2(96f, -4f), 6f, BrassPalette.Ink * 0.9f);
            BrassDraw.LineWorld(sb, ground - new Vector2(92f, 4f), ground + new Vector2(92f, -4f), 4f, BrassPalette.SlagOrange);
            BrassDraw.LineWorld(sb, NPC.Center, ground, 2f, BrassPalette.BloodBright * (0.45f + 0.45f * frac));
            BrassDraw.RingWorld(sb, ground - Vector2.UnitY * 18f, 92f - frac * 52f, 2f, BrassPalette.ParryGold * 0.85f, 16);
        }
        else if (Move is BrassMove.GoldenCleaverSweep or BrassMove.ExecutionerVolley)
        {
            BrassDraw.RingWorld(sb, NPC.Center, 58f + (1f - frac) * 44f, 4f, BrassPalette.Ink * 0.85f, 20);
            BrassDraw.RingWorld(sb, NPC.Center, 58f + (1f - frac) * 44f, 2f, accent, 20);
        }
    }

    private static void DrawWorldArenaStage(SpriteBatch sb, in BrassBattleState s)
    {
        float time = (float)(Main.GameUpdateCount % 360000);
        float flash = BattleEffects.Flash;
        Vector2 c = s.Center;

        // 1. Virtual Arena Perimeter Iron-Brass Chains (subtle boundary signifiers, zero tile changes)
        if (s.Fade > 0.05f)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 postBase = c + new Vector2(side * 760f, 0f);
                BrassDraw.DrawChainSegmentWorld(sb, postBase - new Vector2(0f, 340f), postBase,
                    BrassPalette.IronDark, BrassPalette.BrassDark, 0.55f * s.Fade);
            }
        }

        // 2. Phase II+: Virtual Battlefield Fractures & Steel-Gold Refuge Wards (zero tile edits!)
        if (s.FissureSplit > 0.02f)
        {
            float split = s.FissureSplit;
            bool tideWarn = s.SlagTideTick is > 0 and <= 150;
            bool tideActive = s.SlagTideTick > 150;
            float warnRatio = tideWarn ? s.SlagTideTick / 150f : 0f;

            // Ground lava-blood fracture seam spanning the virtual arena floor
            float halfSpan = 740f * split;
            BrassDraw.LineWorld(sb, c + new Vector2(-halfSpan, 4f), c + new Vector2(halfSpan, 4f), 10f, BrassPalette.Ink * (0.85f * split));
            Color seamCol = tideActive ? BrassPalette.ParryGold : tideWarn ? Color.Lerp(BrassPalette.BloodBright, BrassPalette.SlagOrange, warnRatio) : BrassPalette.BloodMid;
            BrassDraw.LineWorld(sb, c + new Vector2(-halfSpan, 4f), c + new Vector2(halfSpan, 4f), tideActive ? 6f : 4f, seamCol * (0.90f * split));

            // Jagged downward blood-slag cracks along the floor
            for (int i = -6; i <= 6; i++)
            {
                float fx = c.X + i * 112f;
                if (MathF.Abs(fx - s.RefugeLeftX) < BrassExpedition.RefugeHalfWidth - 10f
                    || MathF.Abs(fx - s.RefugeRightX) < BrassExpedition.RefugeHalfWidth - 10f)
                    continue;

                Vector2 top = new(fx, c.Y + 2f);
                Vector2 bot = new(fx + BrassDraw.HashSigned(i * 19 + 7) * 22f, c.Y + 38f * split);
                BrassDraw.LineWorld(sb, top, bot, 6f, BrassPalette.Ink * (0.82f * split));
                BrassDraw.LineWorld(sb, top, bot, 2f, seamCol * (0.88f * split));

                // Slag Tide rising ember columns / active molten geysers outside Refuge Wards!
                if (tideWarn)
                {
                    float h = MathHelper.Lerp(26f, 118f, warnRatio);
                    BrassDraw.LineWorld(sb, top, top - new Vector2(0f, h), 4f, BrassPalette.SlagOrange * (0.35f + 0.45f * warnRatio));
                }
                else if (tideActive)
                {
                    float h = 112f + MathF.Sin(time * 0.32f + i * 1.7f) * 18f;
                    BrassDraw.LineWorld(sb, top, top - new Vector2(0f, h), 22f, BrassDraw.Additive(BrassPalette.BloodBright, 0.36f * flash));
                    BrassDraw.LineWorld(sb, top, top - new Vector2(0f, h), 10f, BrassPalette.SlagOrange * 0.88f);
                    BrassDraw.LineWorld(sb, top, top - new Vector2(0f, h * 0.85f), 4f, BrassPalette.ParryCore * (0.88f * flash));
                }
            }

            // Two Steel-Gold Refuge Ward Plinths (clear safe zones!)
            DrawRefugeWard(sb, new Vector2(s.RefugeLeftX, c.Y), split, tideWarn || tideActive, time);
            DrawRefugeWard(sb, new Vector2(s.RefugeRightX, c.Y), split, tideWarn || tideActive, time + 40f);
        }

        // 3. Phase IV: Visible Allied Imperial Gunline on both flanks!
        if (s.GunlineDeploy > 0.02f)
        {
            DrawAlliedGunlineFlank(sb, new Vector2(c.X - BrassExpedition.GunlineFlankOffset, c.Y), 1, s, time);
            DrawAlliedGunlineFlank(sb, new Vector2(c.X + BrassExpedition.GunlineFlankOffset, c.Y), -1, s, time + 23f);
        }
    }

    private static void DrawRefugeWard(SpriteBatch sb, Vector2 basePos, float split, bool activeHazard, float time)
    {
        float hw = BrassExpedition.RefugeHalfWidth;
        float pulse = 0.65f + 0.35f * MathF.Sin(time * 0.14f);
        Color wardCol = activeHazard ? BrassPalette.RefugeMint : BrassPalette.AllyCyan;

        // Grounded steel-gold sanctuary plinth (purely visual overlay)
        BrassDraw.BoxOutlinedWorld(sb, basePos - new Vector2(0f, 6f), hw * 2f, 10f, BrassPalette.AllySteelDark, wardCol * (0.85f * split));
        // Twin flanking ward pylons
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 pylon = basePos + new Vector2(side * (hw - 8f), -34f);
            BrassDraw.BoxOutlinedWorld(sb, pylon, 10f, 56f, BrassPalette.AllySteelMid, BrassPalette.AllySteelLight);
            BrassDraw.RectWorld(sb, pylon - new Vector2(0f, 22f), 6f, 6f, wardCol * (pulse * split));
            // Vertical sanctuary barrier guide line when Slag Tide is active/warning
            if (activeHazard)
                BrassDraw.LineWorld(sb, pylon - new Vector2(0f, 28f), pylon - new Vector2(0f, 124f), 2f, wardCol * (0.72f * pulse));
        }

        if (activeHazard)
        {
            BrassDraw.LineWorld(sb, basePos + new Vector2(-hw, -124f), basePos + new Vector2(hw, -124f), 2f, wardCol * (0.65f * pulse));
            // Subtle inner safety wash
            BrassDraw.RectWorld(sb, basePos - new Vector2(0f, 62f), hw * 1.9f, 114f, BrassDraw.Additive(wardCol, 0.10f * pulse * BattleEffects.Flash));
        }
    }

    private static void DrawAlliedGunlineFlank(SpriteBatch sb, Vector2 basePos, int faceDir, in BrassBattleState s, float time)
    {
        float dep = s.GunlineDeploy;
        float riseY = (1f - dep) * 34f;
        Vector2 origin = basePos + new Vector2(0f, riseY);
        float flash = BattleEffects.Flash;
        bool firing = s.GunlineSalvoTick > 0 || s.BroadsideFlashTick > 0;
        bool broadside = s.BroadsideFlashTick > 0;

        // 1. Armored imperial barricade embankment
        BrassDraw.BoxOutlinedWorld(sb, origin - new Vector2(0f, 12f), 112f, 22f, BrassPalette.AllySteelDark, BrassPalette.AllySteelMid);
        BrassDraw.BoxOutlinedWorld(sb, origin - new Vector2(faceDir * 28f, 24f), 36f, 16f, BrassPalette.AllySteelMid, BrassPalette.AllySteelLight);

        // 2. Heavy Lascannon / Autocannon Tripod Emplacement
        Vector2 gunMount = origin + new Vector2(faceDir * 12f, -34f);
        BrassDraw.LineWorld(sb, gunMount, gunMount + new Vector2(-faceDir * 16f, 20f), 4f, BrassPalette.Ink);
        BrassDraw.LineWorld(sb, gunMount, gunMount + new Vector2(faceDir * 12f, 20f), 4f, BrassPalette.Ink);
        BrassDraw.BoxOutlinedWorld(sb, gunMount, 28f, 12f, BrassPalette.AllySteelMid, BrassPalette.BrassLight, faceDir * -0.22f);
        Vector2 muzzle = gunMount + new Vector2(faceDir * 24f, -6f);
        BrassDraw.LineWorld(sb, gunMount, muzzle, 6f, BrassPalette.Ink);
        BrassDraw.LineWorld(sb, gunMount, muzzle, 4f, BrassPalette.AllySteelLight);

        // 3. Three Faceless Imperial Gunline Infantry Silhouettes (2x2 pixel soldiers!)
        for (int i = 0; i < 3; i++)
        {
            Vector2 trooper = origin + new Vector2(-faceDir * (14f + i * 24f), -26f);
            float recoil = firing ? -faceDir * 3f : 0f;
            // Torso & pauldrons
            BrassDraw.BoxOutlinedWorld(sb, trooper + new Vector2(recoil, 0f), 14f, 18f, BrassPalette.AllySteelDark, BrassPalette.AllySteelLight);
            // Faceless visor helm
            BrassDraw.BoxOutlinedWorld(sb, trooper + new Vector2(recoil, -14f), 10f, 10f, BrassPalette.AllySteelMid, BrassPalette.ParryGold);
            BrassDraw.RectWorld(sb, trooper + new Vector2(recoil + faceDir * 3f, -14f), 4f, 2f, BrassPalette.AllyCyan);
            // Aimed rifle barrel
            Vector2 rifleTip = trooper + new Vector2(recoil + faceDir * 18f, -6f);
            BrassDraw.LineWorld(sb, trooper + new Vector2(recoil, -4f), rifleTip, 4f, BrassPalette.Ink);
            BrassDraw.LineWorld(sb, trooper + new Vector2(recoil, -4f), rifleTip, 2f, BrassPalette.AllySteelLight);
            if (firing && (i + (int)time) % 2 == 0)
                BrassDraw.RectWorld(sb, rifleTip + new Vector2(faceDir * 4f, 0f), 8f, 6f, BrassPalette.AllyCyan * flash);
        }

        // 4. Imperial Banner Standard & Interactive Signal Ring
        Vector2 poleBase = origin + new Vector2(-faceDir * 46f, -10f);
        Vector2 poleTop = poleBase - new Vector2(0f, 76f);
        BrassDraw.LineWorld(sb, poleBase, poleTop, 4f, BrassPalette.Ink);
        BrassDraw.LineWorld(sb, poleBase, poleTop, 2f, BrassPalette.BrassLight);
        float sway = MathF.Sin(time * 0.12f) * 4f;
        BrassDraw.BoxOutlinedWorld(sb, poleTop + new Vector2(-faceDir * 14f, 16f + sway * 0.3f), 22f, 28f,
            BrassPalette.AllySteelDark, BrassPalette.ParryGold);
        BrassDraw.RectWorld(sb, poleTop + new Vector2(-faceDir * 14f, 16f + sway * 0.3f), 8f, 8f, BrassPalette.ParryGold);

        // Signal Ring + World-Space Gunline Charge Gauge
        bool ready = s.GunlineCharge >= 50f;
        float ringPulse = 0.65f + 0.35f * MathF.Sin(time * 0.18f);
        Color ringCol = broadside ? BrassPalette.ParryCore : ready ? BrassPalette.ParryGold : BrassPalette.AllyCyan;
        BrassDraw.LineWorld(sb, origin + new Vector2(-92f, 2f), origin + new Vector2(92f, 2f), 4f, ringCol * (0.75f * dep * ringPulse));
        ArsenalFx.PixelBar(poleTop - new Vector2(0f, 16f), s.GunlineCharge / 100f, BrassPalette.AllyCyan, BrassPalette.ParryGold, ready, 28f);

        // Broadside muzzle flare
        if (broadside)
        {
            float bRatio = s.BroadsideFlashTick / 42f;
            BrassDraw.RingWorld(sb, muzzle, 18f + (1f - bRatio) * 34f, 4f, BrassPalette.AllyCyan * (bRatio * flash), 16);
            BrassDraw.RectWorld(sb, muzzle, 18f, 14f, BrassPalette.ParryCore * (bRatio * flash));
        }
    }

    /// <summary>
    /// Draws the original "Crucible of Brass" armored war-champion character silhouette:
    /// crested bronze war-helm, dorsal furnace wing-pack, fluted pauldrons &amp; gold-edged
    /// chest grille, articulated armored legs &amp; battle-tabard, 2-segment weapon limbs,
    /// bearded war-cleaver, and flanged crucible maul — tightly readable to the 96x128 hitbox.
    /// </summary>
    private void DrawAvatarBody(
        SpriteBatch sb,
        Vector2 screenPos,
        Color drawColor,
        Vector2 c,
        int dir,
        float tilt,
        float alpha,
        float windupFrac,
        bool striking,
        bool staggered,
        bool golden,
        float crackFrac)
    {
        if (!BrassEngraving.EnsureLoaded()) return;

        float t = (float)(Main.GameUpdateCount % 360000);
        float bob = MathF.Sin(t * 0.08f) * 3.5f;
        Vector2 coreWorld = c + new Vector2(0f, bob);
        Vector2 core = BrassDraw.Snap2(coreWorld) - screenPos;
        float flash = BattleEffects.Flash;
        SpriteEffects dirFx = dir < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        // Blend lighting strongly toward crisp readability so bronze/verdigris stays clear in blood-eclipse night & daylight
        Color bodyLight = Color.Lerp(drawColor, Color.White, 0.72f);
        Color frontTint = bodyLight * alpha;
        Color backTint = Color.Lerp(bodyLight, BrassEngraving.IronDeep, 0.24f) * alpha;

        float corePulse = 0.65f + 0.35f * MathF.Sin(t * 0.16f);
        Color furnaceGlow = staggered ? BrassPalette.ParryCore
            : golden ? BrassPalette.ParryGold
            : Color.Lerp(BrassPalette.BloodBright, BrassPalette.SlagOrange, corePulse);
        Color glowTint = furnaceGlow * (alpha * MathHelper.Clamp((staggered || golden ? 1f : 0.85f) * flash, 0.35f, 1f));

        // 1. Dorsal Furnace Stacks & Bronze Wing-Vanes (behind shoulders)
        Vector2 packPos = core + RotateOffset(-dir * 2f, -20f + (staggered ? 3f : 0f), tilt);
        float packRot = tilt * 0.85f + (staggered ? -dir * 0.08f : 0f);
        DrawSpritePair(sb, BrassEngraving.AvatarBackPack, packPos, new Vector2(29f, 26f), packRot, backTint, glowTint, dirFx);

        // Subtle stepped vent-spark puffs rising from dorsal oxidized chimneys
        if (!BattleEffects.Reduced && !NPC.IsABestiaryIconDummy)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float cyc = (t * 0.045f + (side > 0 ? 0.5f : 0f)) % 1f;
                Vector2 ventBase = packPos + RotateOffset(side * 34f, -44f, packRot);
                Vector2 puff = ventBase + new Vector2(side * cyc * 8f - NPC.velocity.X * cyc * 1.4f, -cyc * 22f);
                float pa = MathF.Sin(cyc * MathHelper.Pi) * 0.75f * alpha * flash;
                BrassDraw.RectScreen(sb, puff.X - 2f, puff.Y - 2f, 4f, 4f, furnaceGlow * pa, 2f);
            }
        }

        // 2. Compute articulated limb & weapon poses
        float cleaverAngle = ComputeWeaponPose(isRightArm: true, dir, windupFrac, striking, staggered, t);
        float maulAngle = ComputeWeaponPose(isRightArm: false, dir, windupFrac, striking, staggered, t);

        // Back Arm (Off-hand Crucible Maul) drawn behind torso for crisp 3D depth separation
        Vector2 backShoulder = core + RotateOffset(-dir * 32f, -14f, tilt);
        Vector2 backHand = backShoulder + maulAngle.ToRotationVector2() * 44f;
        DrawArticulatedArm(sb, backShoulder, backHand, l1: 24f, l2: 28f, bendDir: -dir, backTint, glowTint);
        SpriteEffects maulFx = MathF.Cos(maulAngle) < 0f ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Color maulGlow = (golden ? BrassPalette.ParryGold : furnaceGlow) * (alpha * flash);
        DrawSpritePair(sb, BrassEngraving.AvatarMaul, backHand, new Vector2(10f, 15f), maulAngle, backTint, maulGlow, maulFx);

        // 3. Articulated Armored Legs & Battle-Tabard (clearly grounds the 96x128 silhouette!)
        float dashTrail = MathHelper.Clamp(-NPC.velocity.X * 0.022f, -0.32f, 0.32f);
        bool anvilStomp = Move == BrassMove.AnvilDrop && Stage == StageStrike;
        float strideWave = MathF.Sin(t * 0.09f) * 0.08f;

        float backLegRot = tilt * 0.5f + dashTrail - dir * (anvilStomp ? 0.24f : staggered ? 0.18f : 0.14f) - strideWave;
        float frontLegRot = tilt * 0.5f + dashTrail + dir * (anvilStomp ? 0.22f : staggered ? -0.10f : 0.16f) + strideWave;

        Vector2 backHip = core + RotateOffset(-dir * 14f, 18f, tilt);
        Vector2 frontHip = core + RotateOffset(dir * 12f, 16f, tilt);
        DrawSpritePair(sb, BrassEngraving.AvatarLeg, backHip, new Vector2(11f, 4f), backLegRot, backTint, glowTint, dirFx);
        DrawSpritePair(sb, BrassEngraving.AvatarLeg, frontHip, new Vector2(11f, 4f), frontLegRot, frontTint, glowTint, dirFx);

        Vector2 waistPos = core + RotateOffset(0f, 16f, tilt);
        float tabardSway = tilt * 0.6f + dashTrail * 1.15f + MathF.Sin(t * 0.11f) * 0.06f;
        DrawSpritePair(sb, BrassEngraving.AvatarTasset, waistPos, new Vector2(12f, 2f), tabardSway, frontTint, Color.Transparent, dirFx);

        // 4. Sculpted Bronze Cuirass, Fluted Pauldrons & Ornate Furnace Chest Grille
        Vector2 torsoPos = core + RotateOffset(0f, -4f, tilt);
        DrawSpritePair(sb, BrassEngraving.AvatarTorso, torsoPos, new Vector2(25f, 21f), tilt, frontTint, glowTint, dirFx);

        // Extra readable furnace core flare when Clash-Staggered or telegraphing Golden-Sign
        if (!BattleEffects.Reduced && (staggered || golden))
        {
            Vector2 heartPos = core + RotateOffset(0f, -2f, tilt);
            float hPulse = 0.24f + 0.16f * MathF.Sin(t * 0.28f);
            Color hCol = staggered ? BrassPalette.ParryCore : BrassPalette.ParryGold;
            BrassDraw.RectScreen(sb, heartPos.X - 14f, heartPos.Y - 16f, 28f, 32f,
                BrassDraw.Additive(hCol, hPulse * alpha * flash), 2f);
        }

        // 5. Subtle Segmented Iron-Gold Halo behind the War-Helm + Crested Bronze War-Helm
        Vector2 helmNeck = core + RotateOffset(dir * 2f, -32f + (staggered ? 6f : 0f), tilt);
        float helmRot = tilt * 0.8f + (staggered ? dir * 0.18f : striking ? dir * 0.08f : 0f);
        if (!BattleEffects.Reduced)
        {
            Vector2 haloCenter = core + RotateOffset(dir * 2f, -48f + (staggered ? 6f : 0f), tilt);
            float spin = t * (staggered ? 0.015f : 0.045f);
            DrawArcScreen(sb, haloCenter, 24f, 4f, BrassPalette.Ink * (0.65f * alpha), 10, spin, MathHelper.Pi * 1.35f);
            DrawArcScreen(sb, haloCenter, 24f, 2f, (golden ? BrassPalette.ParryGold : BrassEngraving.GoldTrim) * (0.80f * alpha), 10, spin, MathHelper.Pi * 1.35f);
        }
        DrawSpritePair(sb, BrassEngraving.AvatarHelm, helmNeck, new Vector2(15f, 24f), helmRot, frontTint, glowTint, dirFx);

        // 6. Foreground Primary Arm (Articulated Shoulder -> Elbow -> Fluted Vambrace -> Bearded War-Cleaver)
        Vector2 frontShoulder = core + RotateOffset(dir * 32f, -14f, tilt);
        Vector2 frontHand = frontShoulder + cleaverAngle.ToRotationVector2() * 46f;
        DrawArticulatedArm(sb, frontShoulder, frontHand, l1: 24f, l2: 28f, bendDir: dir, frontTint, glowTint);

        SpriteEffects cleaverFx = dir < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Color cleaverGlow = (golden ? BrassPalette.ParryCore : striking ? BrassPalette.ParryGold : BrassPalette.SlagOrange)
            * (alpha * MathHelper.Clamp((golden || striking ? 1f : 0.78f) * flash, 0.35f, 1f));
        DrawSpritePair(sb, BrassEngraving.AvatarCleaver, frontHand, new Vector2(14f, 14f), cleaverAngle, frontTint, cleaverGlow, cleaverFx);

        // 7. Staged Defeat Shatter Cracks
        if (crackFrac > 0.05f)
        {
            for (int i = 0; i < 6; i++)
            {
                float a = i * (MathHelper.TwoPi / 6f) + 0.4f;
                Vector2 end = coreWorld + a.ToRotationVector2() * (20f + crackFrac * 54f);
                BrassDraw.LineWorld(sb, coreWorld, end, 4f, BrassPalette.ParryCore * (alpha * flash));
            }
        }
    }

    private static Vector2 RotateOffset(float x, float y, float rot)
    {
        float cos = MathF.Cos(rot);
        float sin = MathF.Sin(rot);
        return new Vector2(x * cos - y * sin, x * sin + y * cos);
    }

    private static void DrawArcScreen(SpriteBatch sb, Vector2 center, float radius, float thickness, Color color, int edges, float start, float span)
    {
        Vector2 prev = center + start.ToRotationVector2() * radius;
        for (int i = 1; i <= edges; i++)
        {
            float a = start + span * i / edges;
            Vector2 next = center + a.ToRotationVector2() * radius;
            BrassDraw.LineScreen(sb, prev, next, thickness, color, 2f);
            prev = next;
        }
    }

    private static void DrawSpritePair(
        SpriteBatch sb,
        in BrassEngraving.SpritePair pair,
        Vector2 screenPos,
        Vector2 logicalPivot,
        float rotation,
        Color albedoTint,
        Color glowTint,
        SpriteEffects fx)
    {
        if (!pair.Valid) return;
        Vector2 origin = pair.Pivot(logicalPivot.X, logicalPivot.Y);
        sb.Draw(pair.Albedo, screenPos, null, albedoTint, rotation, origin, 1f, fx, 0f);
        if (glowTint.A > 0 || glowTint.R > 0 || glowTint.G > 0 || glowTint.B > 0)
            sb.Draw(pair.Glow, screenPos, null, glowTint, rotation, origin, 1f, fx, 0f);
    }

    private static void DrawArticulatedArm(
        SpriteBatch sb,
        Vector2 shoulder,
        Vector2 hand,
        float l1,
        float l2,
        int bendDir,
        Color bodyTint,
        Color glowTint)
    {
        Vector2 delta = hand - shoulder;
        float dist = delta.Length();
        float clamped = MathHelper.Clamp(dist, MathF.Abs(l1 - l2) + 2f, l1 + l2 - 1f);
        Vector2 unit = dist > 0.001f ? delta / dist : Vector2.UnitY;
        float a = (l1 * l1 - l2 * l2 + clamped * clamped) / (2f * clamped);
        float h = MathF.Sqrt(MathF.Max(0f, l1 * l1 - a * a));
        Vector2 perp = new(-unit.Y, unit.X);
        if (perp.X * bendDir < 0f)
            perp = -perp;
        Vector2 elbow = shoulder + unit * a + perp * h;

        float upperRot = (elbow - shoulder).ToRotation();
        float foreRot = (hand - elbow).ToRotation();
        SpriteEffects upperFx = MathF.Cos(upperRot) < 0f ? SpriteEffects.FlipVertically : SpriteEffects.None;
        SpriteEffects foreFx = MathF.Cos(foreRot) < 0f ? SpriteEffects.FlipVertically : SpriteEffects.None;

        DrawSpritePair(sb, BrassEngraving.AvatarUpperArm, shoulder, new Vector2(3f, 6f), upperRot, bodyTint, glowTint, upperFx);
        DrawSpritePair(sb, BrassEngraving.AvatarForearm, elbow, new Vector2(3f, 7f), foreRot, bodyTint, glowTint, foreFx);
    }

    private float ComputeWeaponPose(bool isRightArm, int dir, float windupFrac, bool striking, bool staggered, float t)
    {
        float baseDir = dir > 0 ? 0f : MathHelper.Pi;
        if (staggered)
            return baseDir + (isRightArm ? dir * 1.15f : dir * 2.15f);
        if (Stage == StageTransition)
            return -MathHelper.PiOver2 + (isRightArm ? dir * 0.35f : -dir * 0.35f);

        if (isRightArm)
        {
            if (windupFrac > 0f)
                return baseDir - dir * MathHelper.Lerp(0.55f, 2.15f, windupFrac);
            if (striking)
                return baseDir + dir * 0.68f;
            return baseDir + dir * (0.40f + MathF.Sin(t * 0.09f) * 0.12f);
        }

        if (windupFrac > 0f)
            return baseDir + dir * MathHelper.Lerp(1.25f, 2.25f, windupFrac);
        if (striking)
            return baseDir - dir * 0.32f;
        return baseDir + dir * (1.80f + MathF.Cos(t * 0.08f) * 0.11f);
    }
}
