using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Server-authoritative 4-phase expedition director for Module Velvet (Channel 17, Win Bit 11).
/// Gate: Conquest.Won(4) (enhanced Secrets arena).
/// Owns arena lifecycle, collapsing organ architecture, Living Rose Window sky hazards,
/// Phase IV Allied Silencer Lance reinforcement under a real annihilation countdown,
/// scoped entity cleanup, late-join sync, and victory-gated reward distribution.
/// </summary>
public sealed class VelvetSystem : Expedition
{
    public static VelvetSystem Instance => ModContent.GetInstance<VelvetSystem>();

    public override int Channel => VelvetConst.ChannelId;
    public override bool IsBattle => Active;

    private const byte PacketState = 0;
    private const byte PacketDamageCue = 1;

    private enum VelvetDamageKind : byte
    {
        FinalCadence = 0
    }

    public VelvetPhase Phase { get; private set; }
    public ushort Serial { get; private set; }
    public bool Active => Phase != VelvetPhase.Idle;
    public bool Ending => Phase is VelvetPhase.Won or VelvetPhase.Lost;
    public bool InCombat => Phase is VelvetPhase.Phase1 or VelvetPhase.Phase2 or VelvetPhase.Phase3 or VelvetPhase.Phase4;

    public int PhaseTick { get; private set; }
    public int TotalAge { get; private set; }
    public Vector2 ArenaCenter { get; private set; }
    public Vector2 LeftAlcove { get; private set; }
    public Vector2 RightAlcove { get; private set; }
    public int BossIndex { get; private set; } = -1;
    public int AwayTicks { get; private set; }

    // Phase II & III battlefield telemetry (synced)
    public int ChoirSurgeCharge { get; private set; } // 0..180 ticks until Organ Choir Surge fires
    public int ResonatorNpcIndex { get; private set; } = -1;
    public float RoseBloom { get; private set; }      // 0..1 sky Rose Window open factor
    public float RoseRotation { get; private set; }
    public float SpaceStrain { get; private set; }    // 0..1 Phase III/IV reality distortion

    // Phase IV Annihilation Countdown & Allied Silencer Lance (synced)
    public int CountdownTicks { get; private set; }
    public byte SealsBroken { get; private set; }
    public bool LanceArrived { get; private set; }
    public bool GrandStrikeFired { get; private set; }
    public int GrandStrikeTick { get; private set; }
    public Vector2 LancePos { get; private set; }
    public bool BeaconActive { get; private set; }
    public Vector2 BeaconPos { get; private set; }
    public float BeaconCharge { get; private set; } // 0..100
    public int ShackleNpcIndex { get; private set; } = -1;
    public int StaggerTicks { get; private set; }
    public int AcousticSightTicks { get; private set; } // Optional Action 1 visual aid
    public float VisualFade { get; private set; }
    public bool AegisActive => Phase == VelvetPhase.Phase4 && SealsBroken < VelvetConst.TotalSeals;

    // Organ pipe visual landmarks (deterministic from Phase/PhaseTick, zero extra packets needed)
    internal readonly VelvetOrganLandmark[] OrganPipes = new VelvetOrganLandmark[6];

    private int _host = -1;
    private int _syncCooldown;
    private int _organTimer;
    private int _roseTimer;
    private int _resonatorTimer;
    private int _beaconCooldown;
    private int _beaconSlot;
    private bool _tainted;
    private bool _teachingPulseFired;
    private readonly int[] _focusCooldown = new int[Main.maxPlayers];

    // Authoritative damage cue sequencing & same-frame / replay deduplication
    private ushort _serialCounter;
    private uint _damageSeq;
    private readonly ulong[] _cadenceStrikeStamp = new ulong[Main.maxPlayers];
    private ushort _appliedDamageSerial;
    private uint _appliedDamageSeq;
    private ushort _appliedCadenceSerial;
    private readonly ulong[] _appliedDamageKindStamp = new ulong[1];

    public bool HasClearedBefore => Conquest.Won(VelvetConst.WinBit);

    public NPC Boss => (uint)BossIndex < Main.maxNPCs
        && Main.npc[BossIndex] is { active: true } n
        && n.type == ModContent.NPCType<VelvetCantorNpc>()
        ? n : null;

    public bool IsPlayerNearby(Player p) => Active
        && p is { active: true, dead: false, ghost: false }
        && p.DistanceSQ(ArenaCenter) <= VelvetConst.ArenaRadius * VelvetConst.ArenaRadius;

    public bool IsInLocalRenderRange()
    {
        if (Main.dedServ || Main.gameMenu || !Active) return false;
        Player p = Main.LocalPlayer;
        return p is { active: true } && p.DistanceSQ(ArenaCenter) <= 2400f * 2400f;
    }

    public bool IsProtectedByAlcove(Vector2 point)
    {
        if (Phase is not (VelvetPhase.Phase2 or VelvetPhase.ToPhase3)) return false;
        float rSq = VelvetConst.AlcoveRadius * VelvetConst.AlcoveRadius;
        return Vector2.DistanceSquared(point, LeftAlcove - Vector2.UnitY * 32f) <= rSq
            || Vector2.DistanceSquared(point, RightAlcove - Vector2.UnitY * 32f) <= rSq;
    }

    public override void ClearWorld()
    {
        _serialCounter = 0;
        ResetAll();
    }

    public override void OnWorldUnload()
    {
        _serialCounter = 0;
        ResetAll();
    }

    private void ResetAll()
    {
        Phase = VelvetPhase.Idle;
        Serial = 0;
        PhaseTick = 0;
        TotalAge = 0;
        ArenaCenter = Vector2.Zero;
        LeftAlcove = Vector2.Zero;
        RightAlcove = Vector2.Zero;
        BossIndex = -1;
        AwayTicks = 0;
        ChoirSurgeCharge = 0;
        ResonatorNpcIndex = -1;
        RoseBloom = 0f;
        RoseRotation = 0f;
        SpaceStrain = 0f;
        CountdownTicks = 0;
        SealsBroken = 0;
        LanceArrived = false;
        GrandStrikeFired = false;
        GrandStrikeTick = 0;
        LancePos = Vector2.Zero;
        BeaconActive = false;
        BeaconPos = Vector2.Zero;
        BeaconCharge = 0f;
        ShackleNpcIndex = -1;
        StaggerTicks = 0;
        AcousticSightTicks = 0;
        VisualFade = 0f;
        _host = -1;
        _syncCooldown = 0;
        _organTimer = 0;
        _roseTimer = 0;
        _resonatorTimer = 0;
        _beaconCooldown = 0;
        _beaconSlot = 0;
        _tainted = false;
        _teachingPulseFired = false;
        _damageSeq = 0;
        Array.Clear(_cadenceStrikeStamp);
        _appliedDamageSerial = 0;
        _appliedDamageSeq = 0;
        _appliedCadenceSerial = 0;
        Array.Clear(_appliedDamageKindStamp);
        Array.Clear(_focusCooldown);
        InitOrganLandmarks();
    }

    private void InitOrganLandmarks()
    {
        float[] xs = [-520f, -360f, -210f, 210f, 360f, 520f];
        float[] hs = [340f, 410f, 290f, 290f, 410f, 340f];
        for (int i = 0; i < OrganPipes.Length; i++)
        {
            OrganPipes[i] = new VelvetOrganLandmark
            {
                OffsetX = xs[i],
                Height = hs[i],
                State = VelvetOrganState.Hidden,
                CollapseProgress = 0f
            };
        }
    }

    public override string Status(Player p, int value)
    {
        if (!Conquest.Won(VelvetConst.GateBit))
            return Words.Text("Ascension.Velvet.StatusLocked");

        if (!Active)
        {
            return Conquest.Won(VelvetConst.WinBit)
                ? Words.Text("Ascension.Velvet.StatusCleared")
                : Words.Text("Ascension.Velvet.StatusReady");
        }

        return Phase switch
        {
            VelvetPhase.Intro => Conquest.Won(VelvetConst.WinBit)
                ? Words.Text("Ascension.Velvet.StatusIntroSkip")
                : Words.Text("Ascension.Velvet.StatusIntro"),
            VelvetPhase.Phase1 => Words.Text("Ascension.Velvet.StatusP1"),
            VelvetPhase.ToPhase2 or VelvetPhase.Phase2 => Words.Text("Ascension.Velvet.StatusP2"),
            VelvetPhase.ToPhase3 or VelvetPhase.Phase3 => Words.Text("Ascension.Velvet.StatusP3"),
            VelvetPhase.ToPhase4 or VelvetPhase.Phase4 => SealsBroken < VelvetConst.TotalSeals
                ? Words.Text("Ascension.Velvet.StatusP4Seals", SealsBroken, VelvetConst.TotalSeals, (CountdownTicks + 59) / 60)
                : Words.Text("Ascension.Velvet.StatusP4Finish"),
            VelvetPhase.Won => Words.Text("Ascension.Velvet.StatusWon"),
            VelvetPhase.Lost => Words.Text("Ascension.Velvet.StatusLost"),
            _ => Words.Text("Ascension.Velvet.StatusReady")
        };
    }

    public override void Handle(Player p, int action, int value, Vector2 aim)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || p is not { active: true, dead: false, ghost: false })
            return;

        switch (action)
        {
            case 0:
                HandleStartOrSkip(p);
                break;
            case 1:
                HandleManualFocus(p);
                break;
            case 2:
                HandleVoluntaryWithdraw(p);
                break;
        }
    }

    private void HandleStartOrSkip(Player p)
    {
        // Repeat Action 0 during Intro skips the staged entrance after prior victory.
        if (Active)
        {
            if (Phase == VelvetPhase.Intro && HasClearedBefore && IsPlayerNearby(p))
            {
                SpawnBossIfMissing(p);
                EnterPhase(VelvetPhase.Phase1);
                Words.Announce("Ascension.Velvet.IntroSkipped", VelvetPalette.VelvetBright);
                return;
            }
            Words.Tell(p, "Ascension.Velvet.AlreadyActive", Color.Orange);
            return;
        }

        if (!Conquest.Won(VelvetConst.GateBit))
        {
            Words.Tell(p, "Ascension.Velvet.NeedGate", Color.Orange);
            return;
        }

        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Velvet.NeedClean", Color.Orange);
            return;
        }

        if (Conquest.Busy)
        {
            Words.Tell(p, "Ascension.Velvet.Busy", Color.Orange);
            return;
        }

        if (!p.ZoneOverworldHeight
            || !WorldGen.InWorld((int)(p.Center.X / 16f), (int)(p.Center.Y / 16f), 64)
            || !VelvetConst.TryFindOpenGround(p.Bottom, out Vector2 center))
        {
            Words.Tell(p, "Ascension.Velvet.NeedOpenSky", Color.Orange);
            return;
        }

        ResetAll();
        _serialCounter = (ushort)(0x7000 | ((_serialCounter + 1) & 0x1FFF));
        Serial = _serialCounter;
        _host = p.whoAmI;
        ArenaCenter = center;

        // Locate non-destructive surface spots for Phase II Acoustic Refuge Alcoves
        if (!VelvetConst.TryFindOpenGround(center + new Vector2(-340f, 0f), out Vector2 left))
            left = center + new Vector2(-320f, 0f);
        if (!VelvetConst.TryFindOpenGround(center + new Vector2(340f, 0f), out Vector2 right))
            right = center + new Vector2(320f, 0f);

        LeftAlcove = left;
        RightAlcove = right;
        LancePos = center + new Vector2(-460f, -460f);

        EnterPhase(VelvetPhase.Intro);
        Words.Announce("Ascension.Velvet.Start", VelvetPalette.VelvetBright);
        if (HasClearedBefore)
            Words.Tell(p, "Ascension.Velvet.SkipHint", VelvetPalette.SafeGold);
        BroadcastState();
    }

    private void HandleManualFocus(Player p)
    {
        if (!Active || Ending || !IsPlayerNearby(p))
        {
            Words.Tell(p, "Ascension.Velvet.FocusInactive", Color.Silver);
            return;
        }

        if ((uint)p.whoAmI >= _focusCooldown.Length || _focusCooldown[p.whoAmI] > 0)
        {
            int sec = ((uint)p.whoAmI < _focusCooldown.Length ? _focusCooldown[p.whoAmI] + 59 : 60) / 60;
            Words.Tell(p, "Ascension.Velvet.FocusCooling", Color.Silver, sec);
            return;
        }

        _focusCooldown[p.whoAmI] = VelvetConst.Action1FocusCooldown;

        // Phase IV: Channel Null-Sync into active Silencer Beacon if in range
        if (Phase == VelvetPhase.Phase4 && BeaconActive && p.Distance(BeaconPos) <= 300f)
        {
            BeaconCharge = MathF.Min(100f, BeaconCharge + 35f);
            AcousticSightTicks = Math.Max(AcousticSightTicks, 120);
            Words.Tell(p, "Ascension.Velvet.FocusBeacon", VelvetPalette.SafeGold);
            if (BeaconCharge >= 100f)
                CompleteActiveBeacon();
            BroadcastState();
            return;
        }

        // Phase II: Shatter / crack active Resonator Pipe if in range
        if (Phase == VelvetPhase.Phase2 && (uint)ResonatorNpcIndex < Main.maxNPCs
            && Main.npc[ResonatorNpcIndex] is { active: true } res
            && res.type == ModContent.NPCType<VelvetResonatorNpc>()
            && p.Distance(res.Center) <= 300f)
        {
            int dmg = Math.Max(1, res.lifeMax / 2 + 10);
            res.SimpleStrikeNPC(dmg, 0, false, 0f);
            AcousticSightTicks = Math.Max(AcousticSightTicks, 150);
            Words.Tell(p, "Ascension.Velvet.FocusResonator", VelvetPalette.SafeMint);
            BroadcastState();
            return;
        }

        // General tactical sight aid: illuminates safe gaps & trace vectors for 3s
        AcousticSightTicks = 180;
        Words.Tell(p, "Ascension.Velvet.FocusSight", VelvetPalette.SafeMint);
        BroadcastState();
    }

    private void HandleVoluntaryWithdraw(Player p)
    {
        if (!Active || Ending)
            return;
        bool leaderPresent=(uint)_host<Main.maxPlayers && IsPlayerNearby(Main.player[_host]);
        if (Main.netMode==NetmodeID.Server && p.whoAmI!=_host &&
            (leaderPresent || !IsPlayerNearby(p) || !Conquest.Clean(p)))
        {
            Words.Tell(p, "Ascension.Velvet.HostOnlyWithdraw", Color.Orange);
            return;
        }
        Words.Announce("Ascension.Velvet.Withdrawn", Color.LightSalmon);
        EnterPhase(VelvetPhase.Lost);
    }

    public override void PostUpdateWorld()
    {
        for (int i = 0; i < _focusCooldown.Length; i++)
            if (_focusCooldown[i] > 0) _focusCooldown[i]--;

        if (!Active)
            return;

        PhaseTick++;
        TotalAge++;
        if (StaggerTicks > 0) StaggerTicks--;
        if (AcousticSightTicks > 0) AcousticSightTicks--;

        UpdateVisualCurves();

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        // Track debug/practice taint during singleplayer/server fight
        int nearbyCount = CountNearbyDefenders(out Player nearest, out bool anyTainted);
        if (anyTainted && !Ending)
            _tainted = true;

        // Ending phases: staged restoration or clean withdrawal
        if (Phase == VelvetPhase.Won)
        {
            if (PhaseTick >= VelvetConst.WonDuration)
            {
                ClearVelvetEntities();
                ResetAll();
                BroadcastState();
            }
            else if (++_syncCooldown >= 15)
            {
                _syncCooldown = 0;
                BroadcastState();
            }
            return;
        }

        if (Phase == VelvetPhase.Lost)
        {
            if (PhaseTick >= VelvetConst.LostDuration)
            {
                ClearVelvetEntities();
                ResetAll();
                BroadcastState();
            }
            else if (++_syncCooldown >= 15)
            {
                _syncCooldown = 0;
                BroadcastState();
            }
            return;
        }

        // Withdrawal check when all defenders leave or die
        if (nearbyCount == 0)
        {
            AwayTicks++;
            if (AwayTicks >= VelvetConst.WithdrawalLimit)
            {
                Words.Announce("Ascension.Velvet.FailWithdraw", Color.LightSalmon);
                ClearVelvetEntities();
                EnterPhase(VelvetPhase.Lost);
                return;
            }
        }
        else
        {
            AwayTicks = 0;
        }

        // Phase state machine
        switch (Phase)
        {
            case VelvetPhase.Intro:
                UpdateIntro(nearest);
                break;
            case VelvetPhase.Phase1:
                CheckBossAliveAndTransition();
                break;
            case VelvetPhase.ToPhase2:
                if (PhaseTick >= VelvetConst.Transition2Duration)
                    EnterPhase(VelvetPhase.Phase2);
                break;
            case VelvetPhase.Phase2:
                if (CheckBossAliveAndTransition())
                    UpdatePhase2(nearest);
                break;
            case VelvetPhase.ToPhase3:
                if (PhaseTick >= VelvetConst.Transition3Duration)
                    EnterPhase(VelvetPhase.Phase3);
                break;
            case VelvetPhase.Phase3:
                if (CheckBossAliveAndTransition())
                    UpdatePhase3(nearest);
                break;
            case VelvetPhase.ToPhase4:
                UpdateToPhase4();
                break;
            case VelvetPhase.Phase4:
                if (CheckBossAliveAndTransition())
                    UpdatePhase4(nearest, nearbyCount);
                break;
        }

        if (++_syncCooldown >= 12)
        {
            _syncCooldown = 0;
            BroadcastState();
        }
    }

    private void UpdateVisualCurves()
    {
        float targetFade = Phase switch
        {
            VelvetPhase.Won => 1f - VelvetConst.SmoothStep(120f, VelvetConst.WonDuration, PhaseTick),
            VelvetPhase.Lost => 1f - VelvetConst.SmoothStep(40f, VelvetConst.LostDuration, PhaseTick),
            VelvetPhase.Intro => VelvetConst.SmoothStep(0f, 120f, PhaseTick),
            _ => 1f
        };
        VisualFade = MathHelper.Lerp(VisualFade, targetFade, 0.14f);

        float targetBloom = Phase switch
        {
            VelvetPhase.Phase2 => 0.14f,
            VelvetPhase.ToPhase3 => VelvetConst.SmoothStep(15f, VelvetConst.Transition3Duration - 20f, PhaseTick),
            VelvetPhase.Phase3 => 1f,
            VelvetPhase.ToPhase4 => 1.08f,
            VelvetPhase.Phase4 => GrandStrikeFired
                ? MathHelper.Lerp(1f, 0.25f, VelvetConst.SmoothStep(0f, 90f, GrandStrikeTick))
                : 1.08f,
            VelvetPhase.Won => 0.25f * (1f - VelvetConst.SmoothStep(0f, 130f, PhaseTick)),
            VelvetPhase.Lost => RoseBloom * 0.96f,
            _ => 0f
        };
        RoseBloom = MathHelper.Lerp(RoseBloom, targetBloom, 0.08f);
        RoseRotation += Phase is VelvetPhase.Phase4 ? 0.0085f : 0.0045f;

        float targetStrain = Phase switch
        {
            VelvetPhase.Phase3 => 0.65f,
            VelvetPhase.ToPhase4 => 0.85f,
            VelvetPhase.Phase4 => GrandStrikeFired ? 0.18f : MathHelper.Lerp(0.70f, 1f, 1f - CountdownTicks / (float)VelvetConst.AnnihilationMaxTicks),
            _ => 0f
        };
        SpaceStrain = MathHelper.Lerp(SpaceStrain, targetStrain, 0.06f);

        if (GrandStrikeFired)
            GrandStrikeTick++;

        // Update virtual organ pipe landmark states deterministically on both server and client
        for (int i = 0; i < OrganPipes.Length; i++)
        {
            ref var pipe = ref OrganPipes[i];
            switch (Phase)
            {
                case VelvetPhase.Intro:
                    pipe.State = PhaseTick >= 150 + i * 25 ? VelvetOrganState.Intact : VelvetOrganState.Hidden;
                    pipe.CollapseProgress = 0f;
                    break;
                case VelvetPhase.Phase1:
                    pipe.State = VelvetOrganState.Intact;
                    pipe.CollapseProgress = 0f;
                    break;
                case VelvetPhase.ToPhase2:
                    pipe.State = PhaseTick < 75 ? VelvetOrganState.Cracking : VelvetOrganState.Falling;
                    pipe.CollapseProgress = VelvetConst.SmoothStep(70f, 150f, PhaseTick);
                    break;
                case VelvetPhase.Phase2:
                    pipe.State = VelvetOrganState.Ruined;
                    pipe.CollapseProgress = 1f;
                    break;
                case VelvetPhase.Won:
                    pipe.State = VelvetOrganState.Intact;
                    pipe.CollapseProgress = 1f - VelvetConst.SmoothStep(30f, 180f, PhaseTick);
                    break;
                default:
                    pipe.State = VelvetOrganState.Hidden;
                    pipe.CollapseProgress = 1f;
                    break;
            }
        }
    }

    private void UpdateIntro(Player nearest)
    {
        // Tick 210: Non-lethal visual teaching pulse wave with luminous safe gaps!
        if (!_teachingPulseFired && PhaseTick >= 210)
        {
            _teachingPulseFired = true;
            float angleToPlayer = nearest != null
                ? (nearest.Center - (ArenaCenter - Vector2.UnitY * 140f)).ToRotation()
                : 0f;
            SpawnPulseWave(ArenaCenter - Vector2.UnitY * 140f, 520f, angleToPlayer, 0.56f, teachingOnly: true, damage: 0);
            Words.Announce("Ascension.Velvet.IntroTeach", VelvetPalette.SafeMint);
        }

        // Tick 440: Faceless Cantor materializes through a vertical trace tear!
        if (PhaseTick == 440)
        {
            SpawnBossIfMissing(nearest);
        }

        if (PhaseTick >= VelvetConst.IntroDuration)
        {
            SpawnBossIfMissing(nearest);
            EnterPhase(VelvetPhase.Phase1);
        }
    }

    private void SpawnBossIfMissing(Player target)
    {
        if (Boss != null) return;
        Vector2 spawn = ArenaCenter - Vector2.UnitY * 220f;
        int idx = NPC.NewNPC(new EntitySource_Misc("VelvetExpedition"),
            (int)spawn.X, (int)spawn.Y, ModContent.NPCType<VelvetCantorNpc>(), Target: target?.whoAmI ?? 0);
        if (idx >= 0 && idx < Main.maxNPCs)
        {
            BossIndex = idx;
            NPC n = Main.npc[idx];
            // Scale Classic multiplayer HP fairly by defenders present
            if (Main.netMode == NetmodeID.Server && !Main.expertMode)
            {
                int count = CountNearbyDefenders(out _, out _);
                if (count > 1)
                {
                    float mult = 1f + Math.Min(3, count - 1) * 0.55f + Math.Clamp(count - 4, 0, 4) * 0.18f;
                    n.life = n.lifeMax = (int)MathF.Round(n.lifeMax * mult);
                }
            }
            n.netUpdate = true;
        }
    }

    private bool CheckBossAliveAndTransition()
    {
        NPC boss = Boss;
        if (boss == null)
        {
            // Boss died cleanly -> handled by NotifyBossDefeated, or despawned unexpectedly
            if (!Ending)
            {
                Words.Announce("Ascension.Velvet.FailWithdraw", Color.LightSalmon);
                ClearVelvetEntities();
                EnterPhase(VelvetPhase.Lost);
            }
            return false;
        }

        float hp = boss.life / (float)Math.Max(1, boss.lifeMax);
        if (Phase == VelvetPhase.Phase1 && hp <= VelvetConst.Phase2Threshold + 0.002f)
        {
            EnterPhase(VelvetPhase.ToPhase2);
            return false;
        }
        if (Phase == VelvetPhase.Phase2 && hp <= VelvetConst.Phase3Threshold + 0.002f)
        {
            EnterPhase(VelvetPhase.ToPhase3);
            return false;
        }
        if (Phase == VelvetPhase.Phase3 && hp <= VelvetConst.Phase4Threshold + 0.002f)
        {
            EnterPhase(VelvetPhase.ToPhase4);
            return false;
        }
        return true;
    }

    private void UpdatePhase2(Player nearest)
    {
        _organTimer++;
        _resonatorTimer++;

        // Collapsing Organ Columns: slam 3–4 pipes down leaving a clear Safe Refuge gap!
        int organInterval = Main.expertMode ? 240 : 285;
        if (_organTimer >= organInterval)
        {
            _organTimer = 0;
            int gapSlot = Main.rand.Next(0, 4);
            float baseLeft = ArenaCenter.X - 420f;
            float spacing = 210f;
            int dmg = ScaledProjectileDamage(54);
            for (int i = 0; i < 5; i++)
            {
                if (i == gapSlot) continue; // Guaranteed safe lane between falling pipes
                float colX = baseLeft + i * spacing + Main.rand.NextFloat(-18f, 18f);
                // Keep Acoustic Alcoves clear of direct pipe crushes
                if (MathF.Abs(colX - LeftAlcove.X) < 62f || MathF.Abs(colX - RightAlcove.X) < 62f)
                    continue;
                int delay = i * 10;
                SpawnOrganPipe(new Vector2(colX, ArenaCenter.Y - 480f), ArenaCenter.Y, delay, dmg);
            }
        }

        // Attackable Resonator Core spawns on flank; builds Organ Choir Surge if left unbroken
        bool resAlive = (uint)ResonatorNpcIndex < Main.maxNPCs
            && Main.npc[ResonatorNpcIndex] is { active: true } r
            && r.type == ModContent.NPCType<VelvetResonatorNpc>();

        if (!resAlive)
        {
            ResonatorNpcIndex = -1;
            ChoirSurgeCharge = 0;
            if (_resonatorTimer >= 360)
            {
                _resonatorTimer = 0;
                float side = Main.rand.NextBool() ? -1f : 1f;
                Vector2 pos = ArenaCenter + new Vector2(side * 300f, -155f);
                int id = NPC.NewNPC(new EntitySource_Misc("VelvetExpedition"),
                    (int)pos.X, (int)pos.Y, ModContent.NPCType<VelvetResonatorNpc>());
                if (id >= 0 && id < Main.maxNPCs)
                {
                    ResonatorNpcIndex = id;
                    Main.npc[id].netUpdate = true;
                    Words.Announce("Ascension.Velvet.ResonatorSpawn", VelvetPalette.RoseHot);
                }
            }
        }
        else
        {
            ChoirSurgeCharge++;
            if (ChoirSurgeCharge >= 240)
            {
                // Organ Choir Surge fires: blocked inside Acoustic Alcoves, or avoided via Safe Gaps!
                ChoirSurgeCharge = 0;
                Vector2 from = Main.npc[ResonatorNpcIndex].Center;
                float safeAngle = nearest != null ? (nearest.Center - from).ToRotation() : 0f;
                SpawnPulseWave(from, 960f, safeAngle + 0.55f, Main.expertMode ? 0.42f : 0.50f, false, ScaledProjectileDamage(62));
            }
        }
    }

    private void UpdatePhase3(Player nearest)
    {
        _roseTimer++;
        int interval = Main.expertMode ? 195 : 230;
        if (_roseTimer < interval)
            return;
        _roseTimer = 0;

        Vector2 anchor = nearest != null ? Vector2.Lerp(ArenaCenter, nearest.Center, 0.55f) : ArenaCenter;
        bool sunder = (PhaseTick / interval) % 2 == 0;
        if (sunder)
        {
            // Living Rose Window sunders reality with 3 geometric stained-glass fault lines
            // forming clear safe diamond polygons around the player!
            float baseAngle = Main.rand.NextFloat(-0.35f, 0.35f);
            int dmg = ScaledProjectileDamage(60);
            for (int i = -1; i <= 1; i++)
            {
                float ang = baseAngle + i * 0.62f;
                Vector2 perp = new(-MathF.Sin(ang), MathF.Cos(ang));
                Vector2 offset = perp * (i == 0 ? (Main.rand.NextBool() ? 145f : -145f) : i * 215f);
                Vector2 mid = anchor + offset;
                SpawnRealitySunder(mid, ang, 1180f, dmg);
            }
        }
        else
        {
            // Sky-to-Ground Rose Petal Sky-Lances with an unmistakable Safe Gap corridor!
            int safeLane = Main.rand.Next(1, 4);
            int dmg = ScaledProjectileDamage(58);
            for (int lane = 0; lane < 5; lane++)
            {
                if (lane == safeLane) continue;
                float x = anchor.X + (lane - 2) * 190f;
                SpawnRoseBeam(new Vector2(x, ArenaCenter.Y - 620f), ArenaCenter.Y + 80f, lane * 8, dmg);
            }
        }
    }

    private void UpdateToPhase4()
    {
        if (PhaseTick == 1)
        {
            CountdownTicks = VelvetConst.AnnihilationMaxTicks;
            SealsBroken = 0;
            LanceArrived = false;
            GrandStrikeFired = false;
            GrandStrikeTick = 0;
            BeaconActive = false;
            BeaconCharge = 0f;
            Words.Announce("Ascension.Velvet.Phase4Start", VelvetPalette.RoseHot);
            BroadcastState();
        }

        // Allied Silencer Lance tears through the violet sky halfway through Transition IV!
        if (PhaseTick == 85 && !LanceArrived)
        {
            LanceArrived = true;
            LancePos = ArenaCenter + new Vector2(-420f, -340f);
            Words.Announce("Ascension.Velvet.LanceArrive", VelvetPalette.LanceGold);
            BroadcastState();
        }

        if (LanceArrived)
        {
            Vector2 hoverGoal = ArenaCenter + new Vector2(MathF.Sin(TotalAge * 0.018f) * 280f, -330f);
            LancePos = Vector2.Lerp(LancePos, hoverGoal, 0.08f);
        }

        if (PhaseTick >= VelvetConst.Transition4Duration)
        {
            EnterPhase(VelvetPhase.Phase4);
            DeployNextBeacon();
        }
    }

    private void UpdatePhase4(Player nearest, int nearbyCount)
    {
        // Hover Allied Silencer Lance smoothly above the battlefield
        Vector2 lanceTarget = GrandStrikeFired
            ? ArenaCenter + new Vector2(0f, -430f)
            : ArenaCenter + new Vector2(MathF.Sin(TotalAge * 0.022f) * 320f, -310f + MathF.Cos(TotalAge * 0.03f) * 24f);
        LancePos = Vector2.Lerp(LancePos, lanceTarget, 0.07f);

        // Periodic Rose sky-lances keep pressure crisp while players charge Silencer Beacons
        if (!GrandStrikeFired)
        {
            _roseTimer++;
            if (_roseTimer >= (Main.expertMode ? 220 : 260))
            {
                _roseTimer = 0;
                Vector2 focus = nearest != null ? nearest.Center : ArenaCenter;
                float ang = Main.rand.NextFloat(-0.45f, 0.45f);
                // Never place a fault directly across the center of the active beacon; frame it cleanly!
                Vector2 center = BeaconActive
                    ? BeaconPos + new Vector2(Main.rand.NextBool() ? 190f : -190f, -60f)
                    : focus + new Vector2(160f, -40f);
                SpawnRealitySunder(center, ang, 1080f, ScaledProjectileDamage(58));
                SpawnRealitySunder(center + new Vector2(0f, -210f), -ang, 1080f, ScaledProjectileDamage(58));
            }
        }

        // Real Annihilation Countdown while seals remain unbroken!
        if (SealsBroken < VelvetConst.TotalSeals)
        {
            CountdownTicks--;

            // Announce urgent visual countdown milestones
            if (CountdownTicks is 1200 or 600 or 300)
                Words.Announce("Ascension.Velvet.CountdownWarn", VelvetPalette.RoseHot, CountdownTicks / 60);

            if (CountdownTicks <= 0)
            {
                TriggerFinalCadenceWipe();
                return;
            }

            if (BeaconActive)
            {
                // Spatial Hold charging: any active defender inside BeaconRadius charges the Silencer Beacon!
                int holders = 0;
                foreach (Player p in Main.ActivePlayers)
                {
                    if (!IsPlayerNearby(p)) continue;
                    if (p.DistanceSQ(BeaconPos) <= VelvetConst.BeaconRadius * VelvetConst.BeaconRadius)
                        holders++;
                }

                if (holders > 0)
                {
                    // ~3.4s solo, faster with teammates
                    float rate = 0.49f + Math.Min(3, holders - 1) * 0.24f;
                    BeaconCharge = MathF.Min(100f, BeaconCharge + rate);
                }
                else
                {
                    // Gentle bleed so leaving briefly doesn't erase progress
                    BeaconCharge = MathF.Max(0f, BeaconCharge - 0.05f);
                }

                if (BeaconCharge >= 100f)
                    CompleteActiveBeacon();
            }
            else
            {
                if (_beaconCooldown > 0) _beaconCooldown--;
                else DeployNextBeacon();
            }
        }
    }

    private void DeployNextBeacon()
    {
        if (SealsBroken >= VelvetConst.TotalSeals) return;
        float[] offsets = [-320f, 320f, 0f];
        float ox = offsets[_beaconSlot % offsets.Length];
        _beaconSlot++;

        Vector2 probe = ArenaCenter + new Vector2(ox, 0f);
        if (!VelvetConst.TryFindOpenGround(probe, out Vector2 floor))
            floor = probe;

        BeaconPos = floor - Vector2.UnitY * 42f;
        BeaconCharge = 0f;
        BeaconActive = true;

        // Spawn an orbiting attackable Harmonic Shackle so aggressive combat ALSO accelerates the beacon!
        int sid = NPC.NewNPC(new EntitySource_Misc("VelvetExpedition"),
            (int)BeaconPos.X, (int)(BeaconPos.Y - 72f), ModContent.NPCType<VelvetShackleNpc>());
        if (sid >= 0 && sid < Main.maxNPCs)
        {
            ShackleNpcIndex = sid;
            Main.npc[sid].netUpdate = true;
        }

        Words.Announce("Ascension.Velvet.BeaconDeployed", VelvetPalette.LanceGold, SealsBroken + 1, VelvetConst.TotalSeals);
        BroadcastState();
    }

    internal void NotifyResonatorBroken(Vector2 where)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Phase != VelvetPhase.Phase2) return;
        ResonatorNpcIndex = -1;
        ChoirSurgeCharge = 0;
        StaggerTicks = 110;
        if (Boss is { ModNPC: VelvetCantorNpc cantor })
            cantor.TriggerStagger(110);
        Words.Announce("Ascension.Velvet.ResonatorBroken", VelvetPalette.SafeMint);
        BroadcastState();
    }

    internal void NotifyShackleBroken(Vector2 where)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Phase != VelvetPhase.Phase4 || !BeaconActive) return;
        ShackleNpcIndex = -1;
        BeaconCharge = MathF.Min(100f, BeaconCharge + 52f);
        Words.Announce("Ascension.Velvet.ShackleBroken", VelvetPalette.SafeGold);
        if (BeaconCharge >= 100f)
            CompleteActiveBeacon();
        BroadcastState();
    }

    private void CompleteActiveBeacon()
    {
        BeaconActive = false;
        BeaconCharge = 0f;
        _beaconCooldown = 75;

        // Retire any remaining Shackle for this beacon
        if ((uint)ShackleNpcIndex < Main.maxNPCs && Main.npc[ShackleNpcIndex] is { active: true } sh
            && sh.type == ModContent.NPCType<VelvetShackleNpc>())
        {
            sh.life = 0;
            sh.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: sh.whoAmI);
        }
        ShackleNpcIndex = -1;

        SealsBroken = (byte)Math.Min(VelvetConst.TotalSeals, SealsBroken + 1);
        CountdownTicks = Math.Min(VelvetConst.AnnihilationMaxTicks, CountdownTicks + VelvetConst.SealBonusTicks);

        bool grand = SealsBroken >= VelvetConst.TotalSeals;
        // Fire Allied Silencer Lance beam straight up into the sky Living Rose Window!
        Vector2 skyTarget = ArenaCenter + new Vector2(0f, -720f);
        int spearType = ModContent.ProjectileType<VelvetLanceSpearProj>();
        int pid = Projectile.NewProjectile(new EntitySource_Misc("VelvetExpedition"),
            LancePos, (skyTarget - LancePos).SafeNormalize(-Vector2.UnitY), spearType,
            0, 0f, Main.myPlayer, skyTarget.X, skyTarget.Y, grand ? 1f : 0f);
        if (pid >= 0 && pid < Main.maxProjectiles)
            Main.projectile[pid].netUpdate = true;

        // Shock damage & stagger to the Cantor
        if (Boss is { } boss)
        {
            int shock = Math.Max(1, (int)(boss.lifeMax * (grand ? 0.05f : 0.03f)));
            int floor = grand ? Math.Max(1, (int)(boss.lifeMax * 0.04f)) : Math.Max(1, (int)(boss.lifeMax * VelvetConst.SealedFloorRatio));
            boss.life = Math.Max(floor, boss.life - shock);
            boss.netUpdate = true;
            if (boss.ModNPC is VelvetCantorNpc cantor)
                cantor.TriggerStagger(grand ? 210 : 95);
        }

        if (grand)
        {
            GrandStrikeFired = true;
            GrandStrikeTick = 0;
            StaggerTicks = 210;
            ClearHostileVelvetProjectiles();
            Words.Announce("Ascension.Velvet.GrandStrike", VelvetPalette.LanceGold);
        }
        else
        {
            StaggerTicks = 95;
            Words.Announce("Ascension.Velvet.SealBroken", VelvetPalette.SafeGold, SealsBroken, VelvetConst.TotalSeals);
        }

        BroadcastState();
    }

    private void TriggerFinalCadenceWipe()
    {
        // Real annihilation stake: unleash reality-shatter damage across nearby arena defenders and fail cleanly!
        foreach (Player p in Main.ActivePlayers)
        {
            if (!IsPlayerNearby(p)) continue;
            DispatchDamageCue(p, VelvetDamageKind.FinalCadence, 9999, 0);
        }
        Words.Announce("Ascension.Velvet.FailCountdown", VelvetPalette.RoseHot);
        ClearVelvetEntities();
        EnterPhase(VelvetPhase.Lost);
    }

    private bool DispatchDamageCue(Player target, VelvetDamageKind kind, int damage, sbyte hitDir)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return false;
        if (!Active || Serial == 0 || target is not { active: true, dead: false, ghost: false }) return false;
        if ((uint)target.whoAmI >= Main.maxPlayers || damage <= 0) return false;

        ulong stamp = Main.GameUpdateCount + 1UL;
        if (_cadenceStrikeStamp[target.whoAmI] == stamp)
            return false;
        _cadenceStrikeStamp[target.whoAmI] = stamp;

        uint seq = ++_damageSeq;
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            if (target.whoAmI == Main.myPlayer)
                ApplyLocalDamageCue(Serial, seq, kind, damage, hitDir);
            return true;
        }

        if (Main.netMode == NetmodeID.Server)
        {
            ModPacket pkt = Conquest.Packet(Channel);
            pkt.Write(PacketDamageCue);
            pkt.Write(Serial);
            pkt.Write(seq);
            pkt.Write((byte)target.whoAmI);
            pkt.Write((byte)kind);
            pkt.Write(damage);
            pkt.Write(hitDir);
            pkt.Send(toClient: target.whoAmI);
            return true;
        }

        return false;
    }

    private void TryExecuteClientDamageCue(ushort serial, uint seq, byte targetWhoAmI, VelvetDamageKind kind, int damage, sbyte hitDir)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || Main.dedServ || Main.gameMenu) return;
        if (targetWhoAmI != Main.myPlayer) return;
        if (kind != VelvetDamageKind.FinalCadence) return;
        if (damage <= 0 || damage > 100000) return;

        ApplyLocalDamageCue(serial, seq, kind, damage, hitDir);
    }

    private void ApplyLocalDamageCue(ushort serial, uint seq, VelvetDamageKind kind, int damage, sbyte hitDir)
    {
        if (Main.dedServ || Main.gameMenu) return;
        if (!Active || Serial == 0 || serial == 0 || Serial != serial || seq == 0) return;

        int kindIdx = (int)kind;
        if ((uint)kindIdx >= (uint)_appliedDamageKindStamp.Length) return;

        if (serial == _appliedDamageSerial && seq <= _appliedDamageSeq) return;
        ulong stamp = Main.GameUpdateCount + 1UL;
        if (_appliedDamageKindStamp[kindIdx] == stamp) return;
        if (kind == VelvetDamageKind.FinalCadence && _appliedCadenceSerial == serial) return;

        Player lp = Main.LocalPlayer;
        if (lp is not { active: true, dead: false, ghost: false } || lp.whoAmI != Main.myPlayer) return;

        _appliedDamageSerial = serial;
        _appliedDamageSeq = seq;
        _appliedDamageKindStamp[kindIdx] = stamp;
        if (kind == VelvetDamageKind.FinalCadence)
            _appliedCadenceSerial = serial;

        int dir = Math.Clamp((int)hitDir, -1, 1);
        lp.Hurt(PlayerDeathReason.ByCustomReason(NetworkText.FromKey(Words.Root + "Ascension.Velvet.AnnihilatedDeath", lp.name)),
            damage, dir, dodgeable: false, scalingArmorPenetration: 1f);
    }

    internal void NotifyBossDefeated(Vector2 where)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active || Ending) return;

        ClearVelvetEntities();
        BossIndex = -1;
        EnterPhase(VelvetPhase.Won);

        if (!_tainted)
        {
            Conquest.Win(VelvetConst.WinBit, ArenaCenter);
            int relicType = ModContent.ItemType<VelvetSilencerDiapason>();
            foreach (Player p in Main.ActivePlayers)
            {
                if (p is { active: true } && p.DistanceSQ(ArenaCenter) <= VelvetConst.ArenaRadius * VelvetConst.ArenaRadius
                    && Conquest.Clean(p))
                {
                    Conquest.Give(p, relicType, 1);
                }
            }
            Words.Announce("Ascension.Velvet.Victory", VelvetPalette.LanceGold);
            Conquest.SyncWorld();
        }
        else
        {
            Words.Announce("Ascension.Velvet.VictoryTainted", Color.Silver);
        }

        BroadcastState();
    }

    private void EnterPhase(VelvetPhase next)
    {
        Phase = next;
        PhaseTick = 0;
        _organTimer = 90;
        _roseTimer = 70;
        _resonatorTimer = 140;
        ChoirSurgeCharge = 0;

        if (next is VelvetPhase.ToPhase2 or VelvetPhase.ToPhase3 or VelvetPhase.ToPhase4)
        {
            ClearHostileVelvetProjectiles();
            if (Boss is { ModNPC: VelvetCantorNpc cantor })
                cantor.BeginTransition(next);

            string msg = next switch
            {
                VelvetPhase.ToPhase2 => "Ascension.Velvet.Phase2Start",
                VelvetPhase.ToPhase3 => "Ascension.Velvet.Phase3Start",
                _ => "Ascension.Velvet.Phase4Start"
            };
            if (next != VelvetPhase.ToPhase4)
                Words.Announce(msg, VelvetPalette.VelvetBright);
        }
        else if (next is VelvetPhase.Phase1 or VelvetPhase.Phase2 or VelvetPhase.Phase3 or VelvetPhase.Phase4)
        {
            if (Boss is { ModNPC: VelvetCantorNpc cantor })
                cantor.EnterCombatPhase(next);
        }

        BroadcastState();
    }

    internal int ScaledProjectileDamage(int baseClassic)
    {
        // Lower mode stays fair; Expert/Master scale moderately without unfair one-shots
        float mult = Main.masterMode ? 1.15f : Main.expertMode ? 1.0f : 0.82f;
        return Math.Max(12, (int)MathF.Round(baseClassic * mult));
    }

    internal void SpawnPulseWave(Vector2 origin, float maxRadius, float gapAngle, float gapHalfWidth, bool teachingOnly, int damage)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        // Pack gapHalfWidth (0.2..1.0) and teaching flag (+10f) cleanly into ai[2]
        float packed = Math.Clamp(gapHalfWidth, 0.25f, 1.0f) + (teachingOnly ? 10f : 0f);
        int idx = Projectile.NewProjectile(new EntitySource_Misc("VelvetExpedition"),
            origin, Vector2.Zero, ModContent.ProjectileType<VelvetPulseWaveProj>(),
            teachingOnly ? 0 : damage, 0f, Main.myPlayer, maxRadius, gapAngle, packed);
        if (idx >= 0 && idx < Main.maxProjectiles)
            Main.projectile[idx].netUpdate = true;
    }

    internal void SpawnExecutionerTrace(Vector2 start, Vector2 end, int snapDelay, int damage)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        int idx = Projectile.NewProjectile(new EntitySource_Misc("VelvetExpedition"),
            start, Vector2.Zero, ModContent.ProjectileType<VelvetTraceProj>(),
            damage, 0f, Main.myPlayer, end.X, end.Y, snapDelay);
        if (idx >= 0 && idx < Main.maxProjectiles)
            Main.projectile[idx].netUpdate = true;
    }

    internal void SpawnOrganPipe(Vector2 topPos, float floorY, int staggerDelay, int damage)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        int idx = Projectile.NewProjectile(new EntitySource_Misc("VelvetExpedition"),
            topPos, Vector2.Zero, ModContent.ProjectileType<VelvetOrganPipeProj>(),
            damage, 0f, Main.myPlayer, floorY, staggerDelay, 0f);
        if (idx >= 0 && idx < Main.maxProjectiles)
            Main.projectile[idx].netUpdate = true;
    }

    internal void SpawnRealitySunder(Vector2 midPoint, float angle, float length, int damage)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        int idx = Projectile.NewProjectile(new EntitySource_Misc("VelvetExpedition"),
            midPoint, Vector2.Zero, ModContent.ProjectileType<VelvetSunderProj>(),
            damage, 0f, Main.myPlayer, angle, length, 0f);
        if (idx >= 0 && idx < Main.maxProjectiles)
            Main.projectile[idx].netUpdate = true;
    }

    internal void SpawnRoseBeam(Vector2 topOrigin, float bottomY, int delay, int damage)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        int idx = Projectile.NewProjectile(new EntitySource_Misc("VelvetExpedition"),
            topOrigin, Vector2.Zero, ModContent.ProjectileType<VelvetRoseBeamProj>(),
            damage, 0f, Main.myPlayer, bottomY, delay, 0f);
        if (idx >= 0 && idx < Main.maxProjectiles)
            Main.projectile[idx].netUpdate = true;
    }

    internal void ClearHostileVelvetProjectiles()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        int tTrace = ModContent.ProjectileType<VelvetTraceProj>();
        int tPulse = ModContent.ProjectileType<VelvetPulseWaveProj>();
        int tPipe = ModContent.ProjectileType<VelvetOrganPipeProj>();
        int tSunder = ModContent.ProjectileType<VelvetSunderProj>();
        int tBeam = ModContent.ProjectileType<VelvetRoseBeamProj>();
        int tCresc = ModContent.ProjectileType<VelvetCrescentProj>();

        foreach (Projectile p in Main.ActiveProjectiles)
        {
            int pt = p.type;
            if (pt == tTrace || pt == tPulse || pt == tPipe || pt == tSunder || pt == tBeam || pt == tCresc)
            {
                p.Kill();
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.KillProjectile, number: p.identity, number2: p.owner);
            }
        }
    }

    private void ClearVelvetEntities()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        ClearHostileVelvetProjectiles();

        int tBoss = ModContent.NPCType<VelvetCantorNpc>();
        int tRes = ModContent.NPCType<VelvetResonatorNpc>();
        int tShackle = ModContent.NPCType<VelvetShackleNpc>();

        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type == tBoss || n.type == tRes || n.type == tShackle)
            {
                n.life = 0;
                n.active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: n.whoAmI);
            }
        }
        ResonatorNpcIndex = -1;
        ShackleNpcIndex = -1;
    }

    private int CountNearbyDefenders(out Player nearest, out bool anyTainted)
    {
        nearest = null;
        anyTainted = false;
        int count = 0;
        float best = float.MaxValue;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!IsPlayerNearby(p)) continue;
            count++;
            if (!Conquest.Clean(p)) anyTainted = true;
            float d = p.DistanceSQ(ArenaCenter);
            if (d < best)
            {
                best = d;
                nearest = p;
            }
        }
        return count;
    }

    // =========================================================================
    // Network Synchronization (Late-Join WorldData + Throttled Channel Packets)
    // =========================================================================
    public override void NetSend(BinaryWriter writer) => WritePayload(writer);
    public override void NetReceive(BinaryReader reader) => ReadPayload(reader);

    public override void Read(BinaryReader reader)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        byte op = reader.ReadByte();
        if (op == PacketState)
        {
            ReadPayload(reader);
        }
        else if (op == PacketDamageCue)
        {
            ushort serial = reader.ReadUInt16();
            uint seq = reader.ReadUInt32();
            byte targetWhoAmI = reader.ReadByte();
            var kind = (VelvetDamageKind)reader.ReadByte();
            int damage = reader.ReadInt32();
            sbyte hitDir = reader.ReadSByte();
            TryExecuteClientDamageCue(serial, seq, targetWhoAmI, kind, damage, hitDir);
        }
    }

    private void BroadcastState()
    {
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket packet = Conquest.Packet(Channel);
        packet.Write(PacketState);
        WritePayload(packet);
        packet.Send();
    }

    private void WritePayload(BinaryWriter w)
    {
        w.Write((byte)Phase);
        if (Phase == VelvetPhase.Idle) return;

        w.Write(Serial);
        w.Write(PhaseTick);
        w.Write(TotalAge);
        w.Write(ArenaCenter.X); w.Write(ArenaCenter.Y);
        w.Write(LeftAlcove.X); w.Write(LeftAlcove.Y);
        w.Write(RightAlcove.X); w.Write(RightAlcove.Y);
        w.Write((short)BossIndex);
        w.Write((short)AwayTicks);
        w.Write((short)ChoirSurgeCharge);
        w.Write((short)ResonatorNpcIndex);
        w.Write(RoseBloom);
        w.Write(SpaceStrain);
        w.Write((short)CountdownTicks);
        w.Write(SealsBroken);
        byte flags = (byte)((LanceArrived ? 1 : 0) | (GrandStrikeFired ? 2 : 0) | (BeaconActive ? 4 : 0));
        w.Write(flags);
        w.Write((short)GrandStrikeTick);
        w.Write(LancePos.X); w.Write(LancePos.Y);
        w.Write(BeaconPos.X); w.Write(BeaconPos.Y);
        w.Write(BeaconCharge);
        w.Write((short)ShackleNpcIndex);
        w.Write((short)StaggerTicks);
        w.Write((short)AcousticSightTicks);
    }

    private void ReadPayload(BinaryReader r)
    {
        VelvetPhase next = (VelvetPhase)r.ReadByte();
        if (next == VelvetPhase.Idle)
        {
            ResetAll();
            return;
        }

        Phase = next;
        Serial = r.ReadUInt16();
        PhaseTick = r.ReadInt32();
        TotalAge = r.ReadInt32();
        ArenaCenter = new Vector2(r.ReadSingle(), r.ReadSingle());
        LeftAlcove = new Vector2(r.ReadSingle(), r.ReadSingle());
        RightAlcove = new Vector2(r.ReadSingle(), r.ReadSingle());
        BossIndex = r.ReadInt16();
        AwayTicks = r.ReadInt16();
        ChoirSurgeCharge = r.ReadInt16();
        ResonatorNpcIndex = r.ReadInt16();
        RoseBloom = r.ReadSingle();
        SpaceStrain = r.ReadSingle();
        CountdownTicks = r.ReadInt16();
        SealsBroken = r.ReadByte();
        byte flags = r.ReadByte();
        LanceArrived = (flags & 1) != 0;
        GrandStrikeFired = (flags & 2) != 0;
        BeaconActive = (flags & 4) != 0;
        GrandStrikeTick = r.ReadInt16();
        LancePos = new Vector2(r.ReadSingle(), r.ReadSingle());
        BeaconPos = new Vector2(r.ReadSingle(), r.ReadSingle());
        BeaconCharge = r.ReadSingle();
        ShackleNpcIndex = r.ReadInt16();
        StaggerTicks = r.ReadInt16();
        AcousticSightTicks = r.ReadInt16();
    }
}
