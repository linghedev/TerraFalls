using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Module Orchard (Channel 15, Win Bit 9, requires Conquest.Won(3)).
/// Orchestrates the 4-phase original decaying-garden final avatar encounter:
/// staged playable intro, mutating colossus & stinger duel, creeping roots & split refuge,
/// sky-sized breathing greenhouse devouring the arena, and Phase IV flamethrower + medic
/// reinforcements racing a real annihilation timer.
/// </summary>
public sealed class OrchardSystem : Expedition
{
    public const int AssignedChannel = 15;
    public const int WinBit = 9;
    public const int RequiredGateBit = 3;

    internal const float ArenaRadius = 1720f;
    internal const float BrazierCleanseRadius = 118f;
    internal const float MedicCleanseRadius = 148f;
    internal const int IntroLength = 570;       // 9.5s staged playable entrance
    internal const int TransitionLength = 144;  // 2.4s metamorphosis theatre
    internal const int VictoryLength = 240;     // 4.0s staged collapse & dawn restoration
    internal const int WithdrawalLength = 150;  // 2.5s clean withdrawal fade
    internal const int AwayLimit = 420;         // 7.0s absence timeout
    internal const int PurgeCooldownMax = 900;  // 15.0s optional manual purge cooldown

    internal const int MaxSpikes = 6;
    internal const int MaxSkyColumns = 3;
    internal const int MaxAllies = 3;

    public static OrchardSystem Instance => ModContent.GetInstance<OrchardSystem>();

    public override int Channel => AssignedChannel;
    public override bool IsBattle => Active;

    public OrchardStage Stage { get; private set; }
    public byte Phase { get; private set; }
    public ushort Serial { get; private set; }
    public int Tick { get; private set; }
    public int Age { get; private set; }
    public int BossIndex { get; private set; } = -1;
    public int Away { get; private set; }
    public Vector2 Center { get; private set; }
    public Vector2 LeftBrazier { get; private set; }
    public Vector2 RightBrazier { get; private set; }
    public byte BrazierMask { get; private set; } // bit0:L lit, bit1:R lit, bit2:L choked, bit3:R choked
    public int AnnihilationTicks { get; private set; }
    public int AnnihilationMax { get; private set; }
    public float BreathPhase { get; private set; }
    public OrchardBreath BreathState { get; private set; }
    public int ExposedTicks { get; private set; }
    public int PurgeCooldown { get; private set; }
    public float Fade { get; private set; }
    public int HostPlayer { get; private set; } = -1;
    public int PartySize { get; private set; } = 1;

    internal readonly OrchardRootSpike[] Spikes = new OrchardRootSpike[MaxSpikes];
    internal readonly OrchardSkyColumn[] SkyColumns = new OrchardSkyColumn[MaxSkyColumns];
    internal readonly OrchardAllyUnit[] Allies = new OrchardAllyUnit[MaxAllies];

    public bool Active => Stage != OrchardStage.Idle;
    public bool Ending => Stage is OrchardStage.Victory or OrchardStage.Withdrawal;
    public bool LeftBrazierLit => (BrazierMask & 1) != 0 && (BrazierMask & 4) == 0;
    public bool RightBrazierLit => (BrazierMask & 2) != 0 && (BrazierMask & 8) == 0;
    public bool LeftBrazierChoked => (BrazierMask & 4) != 0;
    public bool RightBrazierChoked => (BrazierMask & 8) != 0;

    internal bool LocalInRange => !Main.dedServ && !Main.gameMenu && Main.LocalPlayer.active
        && Active && Main.LocalPlayer.DistanceSQ(Center) < (ArenaRadius + 420f) * (ArenaRadius + 420f);

    internal NPC BossNpc => (uint)BossIndex < Main.maxNPCs
        && Main.npc[BossIndex] is { active: true } n
        && n.ModNPC is OrchardColossus col
        && col.EncounterSerial == Serial
        ? n : null;

    private int _rootTimer;
    private int _skyTimer;
    private int _brazierSwapTimer;
    private int _podTimer;
    private int _breathCycleTimer;
    private int _flamerBurstTimer;
    private bool _rewardGranted;
    private byte _pendingPhase;

    // Authoritative damage cue sequencing & same-frame / replay deduplication
    private ushort _serialCounter;
    private uint _damageSeq;
    private readonly ulong[] _rootStrikeStamp = new ulong[Main.maxPlayers];
    private readonly ulong[] _annihStrikeStamp = new ulong[Main.maxPlayers];
    private ushort _appliedDamageSerial;
    private uint _appliedDamageSeq;
    private ushort _appliedAnnihSerial;
    private readonly ulong[] _appliedDamageKindStamp = new ulong[2];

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
        Stage = OrchardStage.Idle;
        Phase = 0;
        Serial = 0;
        Tick = Age = Away = 0;
        BossIndex = -1;
        HostPlayer = -1;
        PartySize = 1;
        Center = LeftBrazier = RightBrazier = Vector2.Zero;
        BrazierMask = 0;
        AnnihilationTicks = AnnihilationMax = 0;
        BreathPhase = 0f;
        BreathState = OrchardBreath.Calm;
        ExposedTicks = 0;
        PurgeCooldown = 0;
        Fade = 0f;
        _rootTimer = _skyTimer = _brazierSwapTimer = _podTimer = _breathCycleTimer = _flamerBurstTimer = 0;
        _rewardGranted = false;
        _pendingPhase = 0;
        _damageSeq = 0;
        Array.Clear(_rootStrikeStamp);
        Array.Clear(_annihStrikeStamp);
        _appliedDamageSerial = 0;
        _appliedDamageSeq = 0;
        _appliedAnnihSerial = 0;
        Array.Clear(_appliedDamageKindStamp);
        Array.Clear(Spikes);
        Array.Clear(SkyColumns);
        Array.Clear(Allies);
    }

    public override string Status(Player p, int value)
    {
        if (!Conquest.Won(RequiredGateBit))
            return Words.Text("Ascension.Orchard.StatusGate");
        if (!Active)
            return Words.Text(Conquest.Won(WinBit) ? "Ascension.Orchard.StatusReplay" : "Ascension.Orchard.StatusReady");
        return Stage switch
        {
            OrchardStage.Intro => Words.Text(Conquest.Won(WinBit) ? "Ascension.Orchard.StatusIntroSkip" : "Ascension.Orchard.StatusIntro"),
            OrchardStage.Transition => Words.Text("Ascension.Orchard.StatusShift", _pendingPhase > 0 ? _pendingPhase : Phase),
            OrchardStage.Victory => Words.Text("Ascension.Orchard.StatusVictory"),
            OrchardStage.Withdrawal => Words.Text("Ascension.Orchard.StatusWithdraw"),
            _ => Phase switch
            {
                1 => Words.Text("Ascension.Orchard.StatusP1"),
                2 => Words.Text("Ascension.Orchard.StatusP2"),
                3 => Words.Text("Ascension.Orchard.StatusP3"),
                _ => Words.Text("Ascension.Orchard.StatusP4", Math.Max(0, (AnnihilationTicks + 59) / 60))
            }
        };
    }

    public override void Handle(Player p, int action, int value, Vector2 aim)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || p == null || !p.active || p.dead || p.ghost)
            return;

        switch (action)
        {
            case 0:
                HandleStartOrSkip(p);
                break;
            case 1:
                HandleManualCleanse(p);
                break;
            case 2:
                HandleVoluntaryWithdraw(p);
                break;
        }
    }

    private void HandleStartOrSkip(Player p)
    {
        // Allow repeat Action 0 to skip staged intro after prior victory (Conquest.Won(9)).
        if (Active)
        {
            if (Stage == OrchardStage.Intro && Conquest.Won(WinBit) && p.DistanceSQ(Center) <= ArenaRadius * ArenaRadius)
            {
                SpawnBossAndStartPhase1(p);
                Words.Announce("Ascension.Orchard.IntroSkipped", OrchardPalette.BlightBright);
                BroadcastSnapshot();
                return;
            }
            Words.Tell(p, "Ascension.Orchard.AlreadyActive", Color.Orange);
            return;
        }

        if (!Conquest.Won(RequiredGateBit))
        {
            Words.Tell(p, "Ascension.Orchard.NeedGate", Color.Orange);
            return;
        }

        if (Conquest.Busy)
        {
            Words.Tell(p, "Ascension.Orchard.Busy", Color.Orange);
            return;
        }

        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Orchard.NeedClean", Color.Orange);
            return;
        }

        if (!p.ZoneOverworldHeight || !Crusade.Ground(p.Bottom, out Vector2 center, 32, 64, 10, 26)
            || !WorldGen.InWorld((int)center.X / 16, (int)center.Y / 16, 65))
        {
            Words.Tell(p, "Ascension.Orchard.NeedSurface", Color.Orange);
            return;
        }

        Vector2 left = FindSafePost(center, -1);
        Vector2 right = FindSafePost(center, 1);

        ResetAll();
        _serialCounter = (ushort)(0x6000 | ((_serialCounter + 1) & 0x1FFF));
        Serial = _serialCounter;
        HostPlayer = p.whoAmI;
        Center = center;
        LeftBrazier = left;
        RightBrazier = right;
        BrazierMask = 0b0011; // Both braziers lit cleanly during intro and Phase I
        Stage = OrchardStage.Intro;
        Phase = 1;
        Tick = 0;
        Age = 0;
        Fade = 0.05f;
        PartySize = Math.Clamp(CountNearbyEligible(), 1, 6);

        // Clear any residual Rot on nearby players at fight start
        foreach (Player pl in Main.ActivePlayers)
        {
            if (pl.DistanceSQ(Center) <= ArenaRadius * ArenaRadius)
                SetPlayerRot(pl, 0f, 120);
        }

        Words.Announce("Ascension.Orchard.Begin", OrchardPalette.BlightBright);
        if (Conquest.Won(WinBit))
            Words.Tell(p, "Ascension.Orchard.SkipHint", OrchardPalette.GlassLight);

        BroadcastCue(OrchardCueKind.SkyRoar, Center, 0);
        BroadcastSnapshot();
    }

    private void HandleManualCleanse(Player p)
    {
        if (!Active || Ending || Stage == OrchardStage.Intro)
        {
            Words.Tell(p, "Ascension.Orchard.PurgeNotCombat", Color.Silver);
            return;
        }

        if (p.DistanceSQ(Center) > ArenaRadius * ArenaRadius)
        {
            Words.Tell(p, "Ascension.Orchard.TooFar", Color.Orange);
            return;
        }

        if (PurgeCooldown > 0)
        {
            Words.Tell(p, "Ascension.Orchard.PurgeCooling", Color.Orange, (PurgeCooldown + 59) / 60);
            return;
        }

        bool nearLeft = LeftBrazierLit && p.DistanceSQ(LeftBrazier - Vector2.UnitY * 24f) <= (BrazierCleanseRadius + 48f) * (BrazierCleanseRadius + 48f);
        bool nearRight = RightBrazierLit && p.DistanceSQ(RightBrazier - Vector2.UnitY * 24f) <= (BrazierCleanseRadius + 48f) * (BrazierCleanseRadius + 48f);
        bool nearMedic = Phase >= 4 && Allies[2].Active && p.DistanceSQ(Allies[2].Pos) <= (MedicCleanseRadius + 64f) * (MedicCleanseRadius + 64f);

        if (!nearLeft && !nearRight && !nearMedic)
        {
            Words.Tell(p, "Ascension.Orchard.PurgeNeedAnchor", OrchardPalette.MedicCyan);
            return;
        }

        Vector2 origin = nearMedic ? Allies[2].Pos : nearLeft ? LeftBrazier - Vector2.UnitY * 26f : RightBrazier - Vector2.UnitY * 26f;
        PurgeCooldown = PurgeCooldownMax;

        // Cleanse all nearby players and burn away active root spikes near the anchor!
        foreach (Player pl in Main.ActivePlayers)
        {
            if (pl.dead || pl.ghost || pl.DistanceSQ(Center) > ArenaRadius * ArenaRadius) continue;
            var op = pl.GetModPlayer<OrchardPlayer>();
            SetPlayerRot(pl, MathF.Max(0f, op.Rot - 55f), 360);
            int heal = Math.Min(40, pl.statLifeMax2 - pl.statLife);
            if (heal > 0)
            {
                pl.statLife += heal;
                pl.HealEffect(heal);
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.PlayerLifeMana, number: pl.whoAmI);
            }
        }

        // Scorch creeping roots and unchoke braziers
        BrazierMask = 0b0011;
        for (int i = 0; i < MaxSpikes; i++)
        {
            if (Spikes[i].Active && Spikes[i].Base.DistanceSQ(origin) < 520f * 520f)
                Spikes[i].Active = false;
        }

        // In Phase IV, triggers a synchronized Flamethrower Vanguard volley!
        if (Phase >= 4)
        {
            TriggerFlamerOverload(origin, extendTimer: false);
        }

        Words.Announce("Ascension.Orchard.PurgeFired", OrchardPalette.MedicCyan);
        BroadcastCue(OrchardCueKind.BrazierPurge, origin, 0);
        BroadcastSnapshot();
    }

    private void HandleVoluntaryWithdraw(Player p)
    {
        if (!Active || Ending) return;
        if (p.whoAmI != HostPlayer && Main.netMode == NetmodeID.Server && p.DistanceSQ(Center) > ArenaRadius * ArenaRadius)
        {
            Words.Tell(p, "Ascension.Orchard.TooFar", Color.Orange);
            return;
        }
        BeginWithdrawal("Ascension.Orchard.Withdrawn");
    }

    private static Vector2 FindSafePost(Vector2 center, int side)
    {
        foreach (int dx in new[] { 310, 260, 360, 220, 410, 180 })
        {
            Vector2 probe = center + new Vector2(side * dx, 0f);
            if (Crusade.Ground(probe, out Vector2 floor, 36, 68, 12, 18))
                return floor;
        }
        return center + new Vector2(side * 290f, 0f);
    }

    private int CountNearbyEligible()
    {
        int n = 0;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!p.dead && !p.ghost && p.DistanceSQ(Center) <= ArenaRadius * ArenaRadius)
                n++;
        }
        return n;
    }

    private Player FindNearestDefender(Vector2 from, out int count)
    {
        Player best = null;
        float bestDist = float.MaxValue;
        count = 0;
        foreach (Player p in Main.ActivePlayers)
        {
            if (p.dead || p.ghost || p.DistanceSQ(Center) > ArenaRadius * ArenaRadius) continue;
            count++;
            float d = p.DistanceSQ(from);
            if (d < bestDist)
            {
                bestDist = d;
                best = p;
            }
        }
        return best;
    }

    private void SpawnBossAndStartPhase1(Player target)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        Vector2 spawnPos = Center - new Vector2(0f, 120f);
        int idx = NPC.NewNPC(new EntitySource_WorldEvent("wh40k_orchard"),
            (int)spawnPos.X, (int)spawnPos.Y, ModContent.NPCType<OrchardColossus>(), Target: target.whoAmI);
        if ((uint)idx >= Main.maxNPCs)
        {
            BeginWithdrawal("Ascension.Orchard.Withdrawn");
            return;
        }

        NPC boss = Main.npc[idx];
        if (boss.ModNPC is OrchardColossus col)
        {
            col.EncounterSerial = Serial;
            col.CurrentPhase = 1;
            col.ConfigureForParty(PartySize);
        }
        boss.netUpdate = true;

        BossIndex = idx;
        Stage = OrchardStage.Combat;
        Phase = 1;
        Tick = 0;
        _rootTimer = 150;
        _podTimer = 320;
        _brazierSwapTimer = 420;
        Words.Announce("Ascension.Orchard.Phase1", OrchardPalette.BlightBright);
        BroadcastCue(OrchardCueKind.PhaseShift, spawnPos, 1);
        BroadcastSnapshot();
    }

    internal void RequestPhaseTransition(byte nextPhase)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active || Ending) return;
        if (Stage == OrchardStage.Transition || nextPhase <= Phase || nextPhase > 4) return;

        _pendingPhase = nextPhase;
        Stage = OrchardStage.Transition;
        Tick = 0;
        BreathState = OrchardBreath.Calm;
        ExposedTicks = 0;

        // Clear active hazards briefly so transition theatre reads cleanly without cheap off-screen hits
        Array.Clear(Spikes);
        Array.Clear(SkyColumns);
        ClearOrchardProjectilesOnly();

        if (nextPhase == 2)
        {
            Words.Announce("Ascension.Orchard.Shift2", OrchardPalette.BlightBright);
            BroadcastCue(OrchardCueKind.PhaseShift, Center, 2);
        }
        else if (nextPhase == 3)
        {
            Words.Announce("Ascension.Orchard.Shift3", OrchardPalette.GlassLight);
            BroadcastCue(OrchardCueKind.SkyRoar, Center - Vector2.UnitY * 220f, 3);
        }
        else if (nextPhase == 4)
        {
            AnnihilationMax = Main.expertMode ? 55 * 60 : 65 * 60;
            AnnihilationTicks = AnnihilationMax;
            Words.Announce("Ascension.Orchard.Shift4", OrchardPalette.DangerAmber);
            BroadcastCue(OrchardCueKind.AlliesDrop, Center, 4);
            DeployPhase4Allies();
        }

        BroadcastSnapshot();
    }

    private void CompletePhaseTransition()
    {
        Phase = _pendingPhase;
        _pendingPhase = 0;
        Stage = OrchardStage.Combat;
        Tick = 0;
        _rootTimer = Phase == 2 ? 95 : 80;
        _skyTimer = 140;
        _podTimer = 110;
        _brazierSwapTimer = 380;
        _breathCycleTimer = 120;
        _flamerBurstTimer = 90;

        if (Phase == 2)
        {
            // Choke one brazier so player sees the split refuge rule immediately
            BrazierMask = 0b0111; // Left choked, right lit
            SpawnHeartPod(LeftBrazier + new Vector2(0f, -44f));
            Words.Announce("Ascension.Orchard.Phase2", OrchardPalette.BlightBright);
        }
        else if (Phase == 3)
        {
            BrazierMask = 0b1011; // Right choked, left lit
            SpawnHeartPod(Center + new Vector2(-240f, -90f));
            SpawnHeartPod(Center + new Vector2(240f, -90f));
            Words.Announce("Ascension.Orchard.Phase3", OrchardPalette.GlassLight);
        }
        else if (Phase == 4)
        {
            BrazierMask = 0b0011; // Allies clear both braziers as they break in!
            SpawnHeartPod(Center + new Vector2(-210f, -100f));
            SpawnHeartPod(Center + new Vector2(210f, -100f));
            Words.Announce("Ascension.Orchard.Phase4", OrchardPalette.FlameMid);
        }

        if (BossNpc?.ModNPC is OrchardColossus col)
        {
            col.CurrentPhase = Phase;
            col.OnPhaseEntered(Phase);
            col.NPC.netUpdate = true;
        }

        BroadcastSnapshot();
    }

    private void DeployPhase4Allies()
    {
        Vector2 leftFlamer = FindSafePost(Center, -1) + new Vector2(-78f, 0f);
        Vector2 rightFlamer = FindSafePost(Center, 1) + new Vector2(78f, 0f);
        Vector2 medicSpot = Center + new Vector2(0f, -12f);
        if (Crusade.Ground(Center, out Vector2 floor, 32, 64, 12, 18))
            medicSpot = floor;

        Allies[0] = new OrchardAllyUnit
        {
            Active = true,
            Role = 0,
            Pos = leftFlamer - Vector2.UnitY * 520f,
            Aim = Center - Vector2.UnitY * 80f,
            Dir = 1,
            State = 0,
            Tick = 0
        };
        Allies[1] = new OrchardAllyUnit
        {
            Active = true,
            Role = 1,
            Pos = rightFlamer - Vector2.UnitY * 560f,
            Aim = Center - Vector2.UnitY * 80f,
            Dir = -1,
            State = 0,
            Tick = 0
        };
        Allies[2] = new OrchardAllyUnit
        {
            Active = true,
            Role = 2,
            Pos = medicSpot - Vector2.UnitY * 600f,
            Aim = medicSpot,
            Dir = 1,
            State = 0,
            Tick = 0
        };
    }

    internal void OnHeartPodDestroyed(Vector2 pos)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active || Ending) return;

        // 1. Cleanse Rot and restore health to nearby defenders
        foreach (Player pl in Main.ActivePlayers)
        {
            if (pl.dead || pl.ghost || pl.DistanceSQ(Center) > ArenaRadius * ArenaRadius) continue;
            var op = pl.GetModPlayer<OrchardPlayer>();
            SetPlayerRot(pl, MathF.Max(0f, op.Rot - 36f), 270);
            int heal = Math.Min(35, pl.statLifeMax2 - pl.statLife);
            if (heal > 0)
            {
                pl.statLife += heal;
                pl.HealEffect(heal);
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.PlayerLifeMana, number: pl.whoAmI);
            }
        }

        // 2. Unchoke braziers and expose the Colossus for a punish window!
        BrazierMask = 0b0011;
        ExposedTicks = Math.Max(ExposedTicks, 240); // 4.0s exposed core

        // 3. In Phase III, ruptures the sky greenhouse breath & cancels pending glass cascade!
        if (Phase == 3)
        {
            BreathState = OrchardBreath.Ruptured;
            _breathCycleTimer = 210;
            for (int i = 0; i < MaxSkyColumns; i++)
            {
                if (SkyColumns[i].Active && !SkyColumns[i].IsStriking)
                    SkyColumns[i].Active = false;
            }
            Words.Announce("Ascension.Orchard.PodRuptureSky", OrchardPalette.MedicCyan);
        }
        // 4. In Phase IV, triggers Flamethrower Overload into the Colossus & extends the Annihilation Timer!
        else if (Phase == 4)
        {
            TriggerFlamerOverload(pos, extendTimer: true);
        }
        else
        {
            Words.Announce("Ascension.Orchard.PodCleansed", OrchardPalette.MedicCyan);
        }

        BroadcastCue(OrchardCueKind.PodCleanse, pos, Phase);
        BroadcastSnapshot();
    }

    private void TriggerFlamerOverload(Vector2 origin, bool extendTimer)
    {
        if (extendTimer)
        {
            int bonus = Main.expertMode ? 8 * 60 : 10 * 60;
            AnnihilationTicks = Math.Min(AnnihilationMax, AnnihilationTicks + bonus);
            ExposedTicks = Math.Max(ExposedTicks, 300); // 5.0s exposed core in Phase IV
        }

        if (BossNpc is { active: true } boss && !boss.dontTakeDamage)
        {
            int burst = Math.Max(1200, (int)(boss.lifeMax * 0.045f));
            int floorLife = Math.Max(1, boss.life - burst);
            int applied = boss.life - floorLife;
            if (applied > 0)
            {
                boss.life = floorLife;
                CombatText.NewText(boss.Hitbox, OrchardPalette.FlameMid, applied, dramatic: true);
                boss.netUpdate = true;
            }
        }

        for (int i = 0; i < 2; i++)
        {
            if (Allies[i].Active)
            {
                Allies[i].State = 3;
                Allies[i].Tick = 0;
                Allies[i].Aim = BossNpc?.Center ?? Center - Vector2.UnitY * 140f;
            }
        }

        Words.Announce("Ascension.Orchard.FlamerOverload", OrchardPalette.FlameMid);
        BroadcastCue(OrchardCueKind.FlamerOverload, BossNpc?.Center ?? origin, 0);
    }

    internal void BeginStagedVictory(Vector2 bossDeathPos)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active || Ending) return;

        Stage = OrchardStage.Victory;
        Tick = 0;
        ExposedTicks = 0;
        BreathState = OrchardBreath.Ruptured;
        Array.Clear(Spikes);
        Array.Clear(SkyColumns);
        ClearOrchardActorsExceptBoss();
        ClearOrchardProjectilesOnly();

        // Purge Rot immediately on victory
        foreach (Player pl in Main.ActivePlayers)
        {
            if (pl.DistanceSQ(Center) <= ArenaRadius * ArenaRadius)
                SetPlayerRot(pl, 0f, 360);
        }

        Words.Announce("Ascension.Orchard.Collapsing", OrchardPalette.FlameCore);
        BroadcastCue(OrchardCueKind.CollapseBurst, bossDeathPos, 0);
        BroadcastSnapshot();
    }

    private void CompleteVictory()
    {
        if (_rewardGranted) return;
        _rewardGranted = true;

        bool anyClean = false;
        int relicType = ModContent.ItemType<OrchardCenserRelic>();
        foreach (Player pl in Main.ActivePlayers)
        {
            if (pl.ghost || pl.DistanceSQ(Center) > ArenaRadius * ArenaRadius) continue;
            if (Conquest.Clean(pl))
            {
                anyClean = true;
                Conquest.Give(pl, relicType, 1);
            }
        }

        if (anyClean)
        {
            Conquest.Win(WinBit, Center);
            var src = new EntitySource_WorldEvent("wh40k_orchard_loot");
            Item.NewItem(src, (int)Center.X - 16, (int)Center.Y - 48, 32, 32, ModContent.ItemType<RotHeart>(), Main.rand.Next(5, 9));
            Item.NewItem(src, (int)Center.X - 16, (int)Center.Y - 48, 32, 32, ModContent.ItemType<CeramiteBar>(), Main.rand.Next(6, 11));
        }

        Words.Announce("Ascension.Orchard.Victory", Color.Gold);
        BroadcastCue(OrchardCueKind.VictoryFanfare, Center, 0);
    }

    private void BeginWithdrawal(string messageKey)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active || Ending) return;

        Stage = OrchardStage.Withdrawal;
        Tick = 0;
        Array.Clear(Spikes);
        Array.Clear(SkyColumns);
        ClearAllOrchardActors();
        ClearOrchardProjectilesOnly();

        foreach (Player pl in Main.ActivePlayers)
        {
            if (pl.DistanceSQ(Center) <= ArenaRadius * ArenaRadius)
                SetPlayerRot(pl, 0f, 0);
        }

        Words.Announce(messageKey, Color.LightSalmon);
        BroadcastSnapshot();
    }

    private void ClearOrchardActorsExceptBoss()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        int podType = ModContent.NPCType<OrchardHeartPod>();
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type == podType && n.ModNPC is OrchardHeartPod pod && pod.EncounterSerial == Serial)
                BattleOrigin.Remove(n);
        }
    }

    private void ClearAllOrchardActors()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        int bossType = ModContent.NPCType<OrchardColossus>();
        int podType = ModContent.NPCType<OrchardHeartPod>();
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type == bossType && n.ModNPC is OrchardColossus col && col.EncounterSerial == Serial)
                BattleOrigin.Remove(n);
            else if (n.type == podType && n.ModNPC is OrchardHeartPod pod && pod.EncounterSerial == Serial)
                BattleOrigin.Remove(n);
        }
        BossIndex = -1;
    }

    private void ClearOrchardProjectilesOnly()
    {
        // Strictly scoped to Orchard's own projectile types — NEVER kills unrelated projectiles!
        int hazardType = ModContent.ProjectileType<OrchardHazardProj>();
        int allyFlameType = ModContent.ProjectileType<OrchardAllyFlameProj>();
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.type != hazardType && p.type != allyFlameType) continue;
            p.Kill();
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.KillProjectile, number: p.identity, number2: p.owner);
        }
    }

    internal int CountActiveHeartPods()
    {
        int podType = ModContent.NPCType<OrchardHeartPod>();
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type == podType && n.ModNPC is OrchardHeartPod pod && pod.EncounterSerial == Serial)
                count++;
        }
        return count;
    }

    internal void SpawnHeartPod(Vector2 nearPos)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        int cap = Phase >= 3 ? 3 : Phase == 2 ? 2 : 1;
        if (CountActiveHeartPods() >= cap) return;

        Vector2 pos = nearPos;
        if (Crusade.Ground(nearPos, out Vector2 floor, 36, 48, 12, 18))
            pos = floor - new Vector2(0f, 34f);

        if (!WorldGen.InWorld((int)pos.X / 16, (int)pos.Y / 16, 20)) return;
        int idx = NPC.NewNPC(new EntitySource_WorldEvent("wh40k_orchard"),
            (int)pos.X, (int)pos.Y, ModContent.NPCType<OrchardHeartPod>());
        if ((uint)idx >= Main.maxNPCs) return;

        NPC n = Main.npc[idx];
        if (n.ModNPC is OrchardHeartPod pod)
        {
            pod.EncounterSerial = Serial;
            pod.PhaseTier = Phase;
            pod.ConfigureLife(PartySize, Phase);
        }
        n.netUpdate = true;
    }

    internal void SpawnRootSpike(Vector2 targetGround, byte variant = 0)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        if (!Crusade.Ground(targetGround, out Vector2 floor, 36, 96, 14, 22))
            floor = new Vector2(targetGround.X, Center.Y);

        for (int i = 0; i < MaxSpikes; i++)
        {
            if (Spikes[i].Active) continue;
            Spikes[i] = new OrchardRootSpike
            {
                Active = true,
                Base = floor,
                Age = 0,
                MaxAge = OrchardRootSpike.TelegraphTicks + OrchardRootSpike.EruptTicks + 20,
                Variant = variant
            };
            return;
        }
    }

    private void SpawnSkyColumn(float worldX)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        for (int i = 0; i < MaxSkyColumns; i++)
        {
            if (SkyColumns[i].Active) continue;
            SkyColumns[i] = new OrchardSkyColumn
            {
                Active = true,
                WorldX = worldX,
                Age = 0,
                MaxAge = OrchardSkyColumn.TelegraphTicks + OrchardSkyColumn.StrikeTicks + 14,
                ShardsFired = 0
            };
            return;
        }
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || !Active) return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            ClientPredictTick();
            return;
        }

        Age++;
        Tick++;
        if (PurgeCooldown > 0) PurgeCooldown--;
        if (ExposedTicks > 0) ExposedTicks--;
        BreathPhase = (BreathPhase + (Phase >= 3 ? 0.032f : 0.018f)) % MathHelper.TwoPi;

        if (Stage == OrchardStage.Victory)
        {
            Fade = MathHelper.Clamp((VictoryLength - Tick) / 80f, 0f, 1f);
            if (Tick is 45 or 95 or 145)
                BroadcastCue(OrchardCueKind.CollapseBurst, Center + Main.rand.NextVector2Circular(120f, 90f), 0);
            if (Tick == 150)
            {
                ClearAllOrchardActors();
                CompleteVictory();
            }
            if (Tick >= VictoryLength)
            {
                ResetAll();
                BroadcastSnapshot();
            }
            return;
        }

        if (Stage == OrchardStage.Withdrawal)
        {
            Fade = MathHelper.Clamp((WithdrawalLength - Tick) / 70f, 0f, 1f);
            if (Tick >= WithdrawalLength)
            {
                ResetAll();
                BroadcastSnapshot();
            }
            return;
        }

        Fade = MathHelper.Clamp(Age / 65f, 0f, 1f);

        Player defender = FindNearestDefender(Center, out int present);
        if (defender == null)
        {
            Away++;
            if (Away == 90)
                Words.Announce("Ascension.Orchard.AbandonWarn", Color.Orange);
            if (Away >= AwayLimit)
            {
                BeginWithdrawal("Ascension.Orchard.Withdrawn");
                return;
            }
            if (Away % 20 == 1) BroadcastSnapshot();
            return;
        }

        bool returned = Away > 0;
        Away = 0;

        switch (Stage)
        {
            case OrchardStage.Intro:
                UpdateIntro(defender);
                break;
            case OrchardStage.Transition:
                if (Tick >= TransitionLength)
                    CompletePhaseTransition();
                else if (Phase >= 4 || _pendingPhase == 4)
                    UpdateAllies(defender);
                break;
            case OrchardStage.Combat:
                UpdateCombat(defender);
                break;
        }

        if (returned || Tick % 12 == 0)
            BroadcastSnapshot();
    }

    private void UpdateIntro(Player defender)
    {
        if (Tick == 150)
            BroadcastCue(OrchardCueKind.SkyRoar, Center - Vector2.UnitY * 180f, 0);
        if (Tick == 360)
            BroadcastCue(OrchardCueKind.PhaseShift, Center - Vector2.UnitY * 90f, 0);
        if (Tick >= IntroLength)
            SpawnBossAndStartPhase1(defender);
    }

    private void UpdateCombat(Player defender)
    {
        NPC boss = BossNpc;
        if (boss == null)
        {
            BeginWithdrawal("Ascension.Orchard.Withdrawn");
            return;
        }

        // 1. Update player Rot attrition & spatial cleansing
        UpdatePlayersRotAndCleanse();

        // 2. Update creeping root spikes
        UpdateRootSpikes(defender);

        // 3. Update sky-sized greenhouse breath & devouring columns (Phase III & IV)
        if (Phase >= 3)
            UpdateSkyGreenhouse(defender);

        // 4. Update Phase II–IV brazier choking & Heart Pod spawning
        UpdateGardenEcosystem(defender);

        // 5. Phase IV Allied Flamethrower + Medic reinforcements & real Annihilation Timer
        if (Phase >= 4)
        {
            UpdateAllies(defender);
            if (AnnihilationTicks > 0)
            {
                AnnihilationTicks--;
                if (AnnihilationTicks is 30 * 60 or 15 * 60 or 5 * 60)
                {
                    Words.Announce("Ascension.Orchard.TimerWarn", OrchardPalette.DangerCrimson, AnnihilationTicks / 60);
                    BroadcastCue(OrchardCueKind.SkyRoar, Center - Vector2.UnitY * 260f, 4);
                }
                if (AnnihilationTicks <= 0)
                {
                    // Greenhouse snaps shut — lethal annihilation wave ends the attempt cleanly
                    foreach (Player pl in Main.ActivePlayers)
                    {
                        if (pl.dead || pl.ghost || pl.DistanceSQ(Center) > ArenaRadius * ArenaRadius) continue;
                        int dmg = Math.Max(180, pl.statLifeMax2);
                        DispatchDamageCue(pl, OrchardDamageKind.Annihilation, dmg, 0);
                    }
                    BroadcastCue(OrchardCueKind.AnnihilationSnap, Center, 0);
                    BeginWithdrawal("Ascension.Orchard.Annihilated");
                    return;
                }
            }
        }
    }

    private void UpdatePlayersRotAndCleanse()
    {
        float baseAmbientPerSec = Phase switch
        {
            1 => 0f,
            2 => Main.expertMode ? 2.8f : 2.0f,
            3 => Main.expertMode ? 4.2f : 3.1f,
            _ => Main.expertMode ? 5.2f : 3.9f
        };
        int pods = CountActiveHeartPods();
        float podBonus = pods * (Main.expertMode ? 1.15f : 0.85f);

        foreach (Player pl in Main.ActivePlayers)
        {
            if (pl.dead || pl.ghost || pl.DistanceSQ(Center) > ArenaRadius * ArenaRadius) continue;
            var op = pl.GetModPlayer<OrchardPlayer>();
            bool inLeft = LeftBrazierLit && pl.DistanceSQ(LeftBrazier - Vector2.UnitY * 24f) <= BrazierCleanseRadius * BrazierCleanseRadius;
            bool inRight = RightBrazierLit && pl.DistanceSQ(RightBrazier - Vector2.UnitY * 24f) <= BrazierCleanseRadius * BrazierCleanseRadius;
            bool inMedic = Phase >= 4 && Allies[2].Active && Allies[2].State >= 1
                && pl.DistanceSQ(Allies[2].Pos) <= MedicCleanseRadius * MedicCleanseRadius;

            float rot = op.Rot;
            if (inMedic)
            {
                rot = MathF.Max(0f, rot - 46f / 60f);
                op.CleansedTicks = Math.Max(op.CleansedTicks, 180);
                if (Tick % 24 == 0 && pl.statLife < pl.statLifeMax2)
                {
                    int h = Math.Min(8, pl.statLifeMax2 - pl.statLife);
                    pl.statLife += h;
                    pl.HealEffect(h);
                    if (Main.netMode == NetmodeID.Server)
                        NetMessage.SendData(MessageID.PlayerLifeMana, number: pl.whoAmI);
                }
            }
            else if (inLeft || inRight)
            {
                rot = MathF.Max(0f, rot - 28f / 60f);
                op.CleansedTicks = Math.Max(op.CleansedTicks, 150);
                if (Tick % 36 == 0 && pl.statLife < pl.statLifeMax2)
                {
                    int h = Math.Min(6, pl.statLifeMax2 - pl.statLife);
                    pl.statLife += h;
                    pl.HealEffect(h);
                    if (Main.netMode == NetmodeID.Server)
                        NetMessage.SendData(MessageID.PlayerLifeMana, number: pl.whoAmI);
                }
            }
            else if (op.CleansedTicks <= 0 && (baseAmbientPerSec > 0f || pods > 0))
            {
                float resist = op.HasOrchardRelic ? 0.65f : 1f;
                rot = MathF.Min(100f, rot + (baseAmbientPerSec + podBonus) * resist / 60f);
            }

            if (op.CleansedTicks > 0)
                pl.AddBuff(ModContent.BuffType<OrchardCleansedBuff>(), Math.Max(30, op.CleansedTicks));
            if (rot >= 30f)
                pl.AddBuff(ModContent.BuffType<OrchardBlightBuff>(), 45);

            op.Rot = rot;
            if (Tick % 12 == 0)
                BroadcastRotSync(pl.whoAmI, rot, op.CleansedTicks);
        }
    }

    internal void AddPlayerRot(Player pl, float amount)
    {
        if (pl == null || !pl.active || pl.dead || pl.ghost) return;
        var op = pl.GetModPlayer<OrchardPlayer>();
        float mult = op.HasOrchardRelic ? 0.65f : 1f;
        if (op.CleansedTicks > 0) mult *= 0.45f;
        op.Rot = MathHelper.Clamp(op.Rot + amount * mult, 0f, 100f);
        if (op.Rot >= 30f)
            pl.AddBuff(ModContent.BuffType<OrchardBlightBuff>(), 60);
        if (Main.netMode == NetmodeID.Server)
            BroadcastRotSync(pl.whoAmI, op.Rot, op.CleansedTicks);
    }

    private void SetPlayerRot(Player pl, float rot, int cleansedTicks)
    {
        var op = pl.GetModPlayer<OrchardPlayer>();
        op.Rot = MathHelper.Clamp(rot, 0f, 100f);
        op.CleansedTicks = Math.Max(op.CleansedTicks, cleansedTicks);
        if (cleansedTicks > 0)
            pl.AddBuff(ModContent.BuffType<OrchardCleansedBuff>(), cleansedTicks);
        if (Main.netMode == NetmodeID.Server)
            BroadcastRotSync(pl.whoAmI, op.Rot, op.CleansedTicks);
    }

    private void UpdateRootSpikes(Player defender)
    {
        for (int i = 0; i < MaxSpikes; i++)
        {
            ref var sp = ref Spikes[i];
            if (!sp.Active) continue;
            sp.Age++;
            if (sp.Age == OrchardRootSpike.TelegraphTicks)
            {
                // Spawn erupting thorny hazard hit check & projectile shards
                int dmg = Main.expertMode ? 52 : 40;
                Vector2 tip = sp.Base - new Vector2(0f, 64f);
                foreach (Player pl in Main.ActivePlayers)
                {
                    if (pl.dead || pl.ghost) continue;
                    Rectangle zone = new((int)(sp.Base.X - OrchardRootSpike.HalfWidth), (int)(sp.Base.Y - OrchardRootSpike.MaxHeight),
                        (int)(OrchardRootSpike.HalfWidth * 2f), (int)OrchardRootSpike.MaxHeight);
                    if (pl.Hitbox.Intersects(zone))
                    {
                        if (DispatchDamageCue(pl, OrchardDamageKind.RootSpike, dmg, (sbyte)Math.Sign(pl.Center.X - sp.Base.X)))
                            AddPlayerRot(pl, 16f);
                    }
                }
                if (sp.Variant == 1 && BossNpc != null)
                {
                    OrchardHazardProj.Fire(BossNpc, tip, new Vector2(-4.2f, -6.4f), OrchardHazardKind.RootThorn, dmg - 6);
                    OrchardHazardProj.Fire(BossNpc, tip, new Vector2(4.2f, -6.4f), OrchardHazardKind.RootThorn, dmg - 6);
                }
            }
            if (sp.Age >= sp.MaxAge)
                sp.Active = false;
        }

        if (Phase < 2) return;
        if (--_rootTimer <= 0)
        {
            int interval = Phase switch { 2 => 118, 3 => 104, _ => 94 };
            if (Main.expertMode) interval -= 14;
            _rootTimer = interval;

            // Predictive root line under defender, leaving clear room to sidestep/jump
            float leadX = Math.Clamp(defender.velocity.X * 14f, -130f, 130f);
            SpawnRootSpike(defender.Bottom + new Vector2(leadX, 0f), (byte)(Phase >= 3 ? 1 : 0));
            if (Phase >= 3)
            {
                float flank = Main.rand.NextBool() ? 185f : -185f;
                SpawnRootSpike(defender.Bottom + new Vector2(leadX + flank, 0f), 0);
            }
        }
    }

    private void UpdateSkyGreenhouse(Player defender)
    {
        // Breathing state machine: Calm -> Inhale (spatial pull) -> Exhale (glass cascade)
        if (--_breathCycleTimer <= 0)
        {
            if (BreathState == OrchardBreath.Calm || BreathState == OrchardBreath.Ruptured)
            {
                BreathState = OrchardBreath.Inhale;
                _breathCycleTimer = 175;
            }
            else if (BreathState == OrchardBreath.Inhale)
            {
                BreathState = OrchardBreath.Exhale;
                _breathCycleTimer = 150;
                BroadcastCue(OrchardCueKind.SkyRoar, Center - Vector2.UnitY * 260f, Phase);
            }
            else
            {
                BreathState = OrchardBreath.Calm;
                _breathCycleTimer = 160;
            }
        }

        // Gentle space-distortion inhale pull (counterable with movement/dashes, never locks controls!)
        if (BreathState == OrchardBreath.Inhale)
        {
            Vector2 mawPull = Center - new Vector2(0f, 340f);
            foreach (Player pl in Main.ActivePlayers)
            {
                if (pl.dead || pl.ghost || pl.DistanceSQ(Center) > ArenaRadius * ArenaRadius) continue;
                Vector2 toMaw = (mawPull - pl.Center).SafeNormalize(-Vector2.UnitY);
                pl.velocity += toMaw * 0.14f;
            }
        }

        // Sky-to-ground Devouring Glass-Shard Columns
        if (--_skyTimer <= 0 && BreathState != OrchardBreath.Ruptured)
        {
            _skyTimer = Phase >= 4 ? (Main.expertMode ? 175 : 210) : (Main.expertMode ? 195 : 230);
            float x0 = MathHelper.Clamp(defender.Center.X + defender.velocity.X * 10f, Center.X - 680f, Center.X + 680f);
            SpawnSkyColumn(x0);
            if (Phase >= 3)
            {
                float offset = x0 > Center.X ? -270f : 270f;
                SpawnSkyColumn(MathHelper.Clamp(x0 + offset, Center.X - 720f, Center.X + 720f));
            }
        }

        int shardDmg = Main.expertMode ? 54 : 42;
        for (int i = 0; i < MaxSkyColumns; i++)
        {
            ref var col = ref SkyColumns[i];
            if (!col.Active) continue;
            col.Age++;
            if (col.IsStriking && (col.Age - OrchardSkyColumn.TelegraphTicks) % 10 == 0 && BossNpc != null)
            {
                float jitterX = Main.rand.NextFloat(-OrchardSkyColumn.HalfWidth * 0.78f, OrchardSkyColumn.HalfWidth * 0.78f);
                Vector2 top = new(col.WorldX + jitterX, Center.Y - 560f);
                bool sap = (col.ShardsFired % 3) == 2;
                OrchardHazardProj.Fire(BossNpc, top, new Vector2(Main.rand.NextFloat(-0.8f, 0.8f), sap ? 8.5f : 11.5f),
                    sap ? OrchardHazardKind.SapGlob : OrchardHazardKind.GlassShard, shardDmg);
                col.ShardsFired++;
            }
            if (col.Age >= col.MaxAge)
                col.Active = false;
        }
    }

    private void UpdateGardenEcosystem(Player defender)
    {
        if (Phase >= 2 && --_brazierSwapTimer <= 0)
        {
            _brazierSwapTimer = Phase >= 4 ? 440 : 390;
            // Alternate choked brazier when any Heart Pod is alive; always keeps at least ONE safe refuge!
            if (CountActiveHeartPods() > 0)
                BrazierMask = LeftBrazierChoked ? (byte)0b1011 : (byte)0b0111;
            else
                BrazierMask = 0b0011;
        }

        if (--_podTimer <= 0)
        {
            _podTimer = Phase switch { 1 => 480, 2 => 340, 3 => 300, _ => 270 };
            int side = Main.rand.NextBool() ? -1 : 1;
            Vector2 spot = Center + new Vector2(side * Main.rand.NextFloat(160f, 360f), -40f);
            SpawnHeartPod(spot);
        }
    }

    private void UpdateAllies(Player defender)
    {
        Vector2 leftGround = FindSafePost(Center, -1) + new Vector2(-78f, 0f);
        Vector2 rightGround = FindSafePost(Center, 1) + new Vector2(78f, 0f);

        for (int i = 0; i < MaxAllies; i++)
        {
            ref var a = ref Allies[i];
            if (!a.Active) continue;
            a.Tick++;

            if (a.State == 0) // Drop-pod descent
            {
                Vector2 dest = i == 0 ? leftGround : i == 1 ? rightGround : Center;
                a.Pos = Vector2.Lerp(a.Pos, dest, 0.14f);
                if (a.Pos.DistanceSQ(dest) < 16f * 16f || a.Tick >= 60)
                {
                    a.Pos = dest;
                    a.State = 1;
                    a.Tick = 0;
                }
                continue;
            }

            if (a.Role == 2) // Apothecary Medic patrols smoothly near arena center & most-rotted defender
            {
                float patrolX = Center.X + MathF.Sin(Age * 0.012f) * 210f;
                Vector2 desired = new(patrolX, Center.Y);
                if (Crusade.Ground(desired, out Vector2 floor, 30, 60, 12, 18))
                    desired = floor;
                a.Pos = Vector2.Lerp(a.Pos, desired, 0.04f);
                a.Dir = defender.Center.X >= a.Pos.X ? (sbyte)1 : (sbyte)-1;
                a.Aim = defender.Center;
                a.State = 2; // Always projecting Triage Sanctuary
            }
            else // Flamethrower Vanguard (Left & Right)
            {
                a.Dir = a.Role == 0 ? (sbyte)1 : (sbyte)-1;
                if (a.State == 3 && a.Tick >= 48)
                {
                    a.State = 1;
                    a.Tick = 0;
                }
                else if (a.State == 2 && a.Tick >= 64)
                {
                    a.State = 1;
                    a.Tick = 0;
                }
            }
        }

        // Periodic allied flamethrower sweeps burning encroaching roots & scorching Heart Pods!
        if (Stage == OrchardStage.Combat && --_flamerBurstTimer <= 0)
        {
            _flamerBurstTimer = 145;
            for (int i = 0; i < 2; i++)
            {
                ref var f = ref Allies[i];
                if (!f.Active || f.State == 0) continue;
                f.State = 2;
                f.Tick = 0;

                // Prefer nearest active Heart Pod or Boss
                Vector2 targetPos = BossNpc?.Center ?? Center - Vector2.UnitY * 120f;
                int podType = ModContent.NPCType<OrchardHeartPod>();
                float bestPod = 580f * 580f;
                foreach (NPC n in Main.ActiveNPCs)
                {
                    if (n.type == podType && n.DistanceSQ(f.Pos) < bestPod)
                    {
                        bestPod = n.DistanceSQ(f.Pos);
                        targetPos = n.Center;
                    }
                }
                f.Aim = targetPos;

                // Burn away root spikes inside this flamethrower's sweep lane!
                for (int s = 0; s < MaxSpikes; s++)
                {
                    if (Spikes[s].Active && Spikes[s].Base.DistanceSQ(f.Pos) < 340f * 340f)
                        Spikes[s].Active = false;
                }

                // Fire 3 visible allied promethium jets
                Vector2 muzzle = f.Pos - new Vector2(-f.Dir * 16f, 34f);
                Vector2 dir = (f.Aim - muzzle).SafeNormalize(new Vector2(f.Dir, -0.25f));
                for (int k = -1; k <= 1; k++)
                {
                    Projectile.NewProjectile(new EntitySource_WorldEvent("wh40k_orchard_ally"),
                        muzzle, dir.RotatedBy(k * 0.12f) * 11.5f,
                        ModContent.ProjectileType<OrchardAllyFlameProj>(), 65, 0f, Main.myPlayer);
                }
            }
        }
    }

    private void ClientPredictTick()
    {
        if (Away > 0 && !Ending) return;
        Age++;
        Tick++;
        if (PurgeCooldown > 0) PurgeCooldown--;
        if (ExposedTicks > 0) ExposedTicks--;
        BreathPhase = (BreathPhase + (Phase >= 3 ? 0.032f : 0.018f)) % MathHelper.TwoPi;
        if (Phase >= 4 && Stage == OrchardStage.Combat && AnnihilationTicks > 0)
            AnnihilationTicks--;
        Fade = Stage switch
        {
            OrchardStage.Victory => MathHelper.Clamp((VictoryLength - Tick) / 80f, 0f, 1f),
            OrchardStage.Withdrawal => MathHelper.Clamp((WithdrawalLength - Tick) / 70f, 0f, 1f),
            _ => MathHelper.Clamp(Age / 65f, 0f, 1f)
        };
        for (int i = 0; i < MaxSpikes; i++)
        {
            if (Spikes[i].Active && ++Spikes[i].Age >= Spikes[i].MaxAge)
                Spikes[i].Active = false;
        }
        for (int i = 0; i < MaxSkyColumns; i++)
        {
            if (SkyColumns[i].Active && ++SkyColumns[i].Age >= SkyColumns[i].MaxAge)
                SkyColumns[i].Active = false;
        }
        for (int i = 0; i < MaxAllies; i++)
        {
            if (Allies[i].Active) Allies[i].Tick++;
        }
    }

    // =========================================================================
    // Networking: Initial World Join (NetSend/NetReceive) + Live Conquest Packets
    // =========================================================================

    public override void NetSend(BinaryWriter writer) => WriteSnapshot(writer);
    public override void NetReceive(BinaryReader reader) => ReadSnapshot(reader);

    private void BroadcastSnapshot()
    {
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket p = Conquest.Packet(Channel);
        p.Write((byte)OrchardPacketKind.Snapshot);
        WriteSnapshot(p);
        p.Send();
    }

    private void BroadcastCue(OrchardCueKind kind, Vector2 where, int extra)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            PlayLocalCue(kind, where, extra);
            return;
        }
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket p = Conquest.Packet(Channel);
        p.Write((byte)OrchardPacketKind.Cue);
        p.Write((byte)kind);
        p.Write(where.X);
        p.Write(where.Y);
        p.Write(extra);
        p.Send();
    }

    private void BroadcastRotSync(int playerIdx, float rot, int cleansedTicks)
    {
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket p = Conquest.Packet(Channel);
        p.Write((byte)OrchardPacketKind.RotSync);
        p.Write((byte)playerIdx);
        p.Write((byte)Math.Clamp((int)MathF.Round(rot), 0, 100));
        p.Write((short)Math.Clamp(cleansedTicks, 0, short.MaxValue));
        p.Send();
    }

    private bool DispatchDamageCue(Player target, OrchardDamageKind kind, int damage, sbyte hitDir)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return false;
        if (!Active || Serial == 0 || target is not { active: true, dead: false, ghost: false }) return false;
        if ((uint)target.whoAmI >= Main.maxPlayers || damage <= 0) return false;

        ulong stamp = Main.GameUpdateCount + 1UL;
        ulong[] table = kind == OrchardDamageKind.Annihilation ? _annihStrikeStamp : _rootStrikeStamp;
        if (table[target.whoAmI] == stamp)
            return false;
        table[target.whoAmI] = stamp;

        uint seq = ++_damageSeq;
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            if (target.whoAmI == Main.myPlayer)
                ApplyLocalDamageCue(Serial, seq, kind, damage, hitDir);
            return true;
        }

        if (Main.netMode == NetmodeID.Server)
        {
            ModPacket p = Conquest.Packet(Channel);
            p.Write((byte)OrchardPacketKind.DamageCue);
            p.Write(Serial);
            p.Write(seq);
            p.Write((byte)target.whoAmI);
            p.Write((byte)kind);
            p.Write(damage);
            p.Write(hitDir);
            p.Send(toClient: target.whoAmI);
            return true;
        }

        return false;
    }

    private void TryExecuteClientDamageCue(ushort serial, uint seq, byte targetWhoAmI, OrchardDamageKind kind, int damage, sbyte hitDir)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || Main.dedServ || Main.gameMenu) return;
        if (targetWhoAmI != Main.myPlayer) return;
        if (kind is not (OrchardDamageKind.Annihilation or OrchardDamageKind.RootSpike)) return;
        if (damage <= 0 || damage > 100000) return;

        ApplyLocalDamageCue(serial, seq, kind, damage, hitDir);
    }

    private void ApplyLocalDamageCue(ushort serial, uint seq, OrchardDamageKind kind, int damage, sbyte hitDir)
    {
        if (Main.dedServ || Main.gameMenu) return;
        if (!Active || Serial == 0 || serial == 0 || Serial != serial || seq == 0) return;

        int kindIdx = (int)kind;
        if ((uint)kindIdx >= (uint)_appliedDamageKindStamp.Length) return;

        // Prevent replay, out-of-order duplicates, same-frame duplicates, or repeat annihilation in one run
        if (serial == _appliedDamageSerial && seq <= _appliedDamageSeq) return;
        ulong stamp = Main.GameUpdateCount + 1UL;
        if (_appliedDamageKindStamp[kindIdx] == stamp) return;
        if (kind == OrchardDamageKind.Annihilation && _appliedAnnihSerial == serial) return;

        Player lp = Main.LocalPlayer;
        if (lp is not { active: true, dead: false, ghost: false } || lp.whoAmI != Main.myPlayer) return;

        _appliedDamageSerial = serial;
        _appliedDamageSeq = seq;
        _appliedDamageKindStamp[kindIdx] = stamp;
        if (kind == OrchardDamageKind.Annihilation)
            _appliedAnnihSerial = serial;

        int dir = Math.Clamp((int)hitDir, -1, 1);
        if (kind == OrchardDamageKind.Annihilation)
        {
            lp.Hurt(PlayerDeathReason.ByCustomReason(NetworkText.FromKey(Words.Root + "Ascension.Orchard.DeathAnnihilation", lp.name)),
                damage, dir, dodgeable: false);
        }
        else if (kind == OrchardDamageKind.RootSpike)
        {
            lp.Hurt(PlayerDeathReason.ByCustomReason(NetworkText.FromKey(Words.Root + "Ascension.Orchard.DeathRoots", lp.name)),
                damage, dir);
        }
    }

    public override void Read(BinaryReader r)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        var kind = (OrchardPacketKind)r.ReadByte();
        if (kind == OrchardPacketKind.Snapshot)
        {
            ReadSnapshot(r);
        }
        else if (kind == OrchardPacketKind.Cue)
        {
            var cue = (OrchardCueKind)r.ReadByte();
            Vector2 where = new(r.ReadSingle(), r.ReadSingle());
            int extra = r.ReadInt32();
            PlayLocalCue(cue, where, extra);
        }
        else if (kind == OrchardPacketKind.RotSync)
        {
            int idx = r.ReadByte();
            float rot = r.ReadByte();
            int cleansed = r.ReadInt16();
            if ((uint)idx < Main.maxPlayers && Main.player[idx].active)
            {
                var op = Main.player[idx].GetModPlayer<OrchardPlayer>();
                op.Rot = rot;
                op.CleansedTicks = cleansed;
            }
        }
        else if (kind == OrchardPacketKind.DamageCue)
        {
            ushort serial = r.ReadUInt16();
            uint seq = r.ReadUInt32();
            byte targetWhoAmI = r.ReadByte();
            var damageKind = (OrchardDamageKind)r.ReadByte();
            int damage = r.ReadInt32();
            sbyte hitDir = r.ReadSByte();
            TryExecuteClientDamageCue(serial, seq, targetWhoAmI, damageKind, damage, hitDir);
        }
    }

    private void WriteSnapshot(BinaryWriter w)
    {
        w.Write((byte)Stage);
        if (Stage == OrchardStage.Idle) return;
        w.Write(Phase);
        w.Write(_pendingPhase);
        w.Write(Serial);
        w.Write(Tick);
        w.Write(Age);
        w.Write(BossIndex);
        w.Write(Away);
        w.Write(Center.X); w.Write(Center.Y);
        w.Write(LeftBrazier.X); w.Write(LeftBrazier.Y);
        w.Write(RightBrazier.X); w.Write(RightBrazier.Y);
        w.Write(BrazierMask);
        w.Write(AnnihilationTicks);
        w.Write(AnnihilationMax);
        w.Write(BreathPhase);
        w.Write((byte)BreathState);
        w.Write(ExposedTicks);
        w.Write(PurgeCooldown);
        w.Write(Fade);

        byte spikeCount = 0;
        for (int i = 0; i < MaxSpikes; i++) if (Spikes[i].Active) spikeCount++;
        w.Write(spikeCount);
        for (int i = 0; i < MaxSpikes; i++)
        {
            if (!Spikes[i].Active) continue;
            w.Write(Spikes[i].Base.X); w.Write(Spikes[i].Base.Y);
            w.Write(Spikes[i].Age); w.Write(Spikes[i].MaxAge); w.Write(Spikes[i].Variant);
        }

        byte colCount = 0;
        for (int i = 0; i < MaxSkyColumns; i++) if (SkyColumns[i].Active) colCount++;
        w.Write(colCount);
        for (int i = 0; i < MaxSkyColumns; i++)
        {
            if (!SkyColumns[i].Active) continue;
            w.Write(SkyColumns[i].WorldX); w.Write(SkyColumns[i].Age); w.Write(SkyColumns[i].MaxAge);
        }

        byte allyCount = 0;
        for (int i = 0; i < MaxAllies; i++) if (Allies[i].Active) allyCount++;
        w.Write(allyCount);
        for (int i = 0; i < MaxAllies; i++)
        {
            if (!Allies[i].Active) continue;
            w.Write(Allies[i].Role);
            w.Write(Allies[i].Pos.X); w.Write(Allies[i].Pos.Y);
            w.Write(Allies[i].Aim.X); w.Write(Allies[i].Aim.Y);
            w.Write(Allies[i].Dir); w.Write(Allies[i].State); w.Write(Allies[i].Tick);
        }
    }

    private void ReadSnapshot(BinaryReader r)
    {
        var stage = (OrchardStage)r.ReadByte();
        if (stage == OrchardStage.Idle)
        {
            ResetAll();
            return;
        }
        Stage = stage;
        Phase = r.ReadByte();
        _pendingPhase = r.ReadByte();
        Serial = r.ReadUInt16();
        Tick = r.ReadInt32();
        Age = r.ReadInt32();
        BossIndex = r.ReadInt32();
        Away = r.ReadInt32();
        Center = new Vector2(r.ReadSingle(), r.ReadSingle());
        LeftBrazier = new Vector2(r.ReadSingle(), r.ReadSingle());
        RightBrazier = new Vector2(r.ReadSingle(), r.ReadSingle());
        BrazierMask = r.ReadByte();
        AnnihilationTicks = r.ReadInt32();
        AnnihilationMax = r.ReadInt32();
        BreathPhase = r.ReadSingle();
        BreathState = (OrchardBreath)r.ReadByte();
        ExposedTicks = r.ReadInt32();
        PurgeCooldown = r.ReadInt32();
        Fade = r.ReadSingle();

        Array.Clear(Spikes);
        byte spikeCount = r.ReadByte();
        for (int i = 0; i < spikeCount; i++)
        {
            var sp = new OrchardRootSpike
            {
                Active = true,
                Base = new Vector2(r.ReadSingle(), r.ReadSingle()),
                Age = r.ReadInt16(),
                MaxAge = r.ReadInt16(),
                Variant = r.ReadByte()
            };
            if (i < MaxSpikes) Spikes[i] = sp;
        }

        Array.Clear(SkyColumns);
        byte colCount = r.ReadByte();
        for (int i = 0; i < colCount; i++)
        {
            var col = new OrchardSkyColumn
            {
                Active = true,
                WorldX = r.ReadSingle(),
                Age = r.ReadInt16(),
                MaxAge = r.ReadInt16()
            };
            if (i < MaxSkyColumns) SkyColumns[i] = col;
        }

        Array.Clear(Allies);
        byte allyCount = r.ReadByte();
        for (int i = 0; i < allyCount; i++)
        {
            var al = new OrchardAllyUnit
            {
                Active = true,
                Role = r.ReadByte(),
                Pos = new Vector2(r.ReadSingle(), r.ReadSingle()),
                Aim = new Vector2(r.ReadSingle(), r.ReadSingle()),
                Dir = r.ReadSByte(),
                State = r.ReadByte(),
                Tick = r.ReadInt16()
            };
            if (al.Role < MaxAllies) Allies[al.Role] = al;
        }
    }

    private static void PlayLocalCue(OrchardCueKind kind, Vector2 where, int extra)
    {
        if (Main.dedServ || Main.gameMenu) return;
        switch (kind)
        {
            case OrchardCueKind.PhaseShift:
                BattleEffects.Play("Roar", where, 0.85f, -0.22f);
                BattleEffects.Kick(where, 7.5f, 1600f);
                EngineEffects.SpawnShockwave(where, 20f, 220f, OrchardPalette.BlightBright, OrchardPalette.DangerAmber, 26, false);
                EngineEffects.SpawnDebris(where, 18, 4f, 10f, OrchardPalette.BarkMid, OrchardPalette.BlightBright, -5f);
                break;
            case OrchardCueKind.PodCleanse:
                BattleEffects.Play("Shield", where, 0.78f, 0.18f);
                BattleEffects.Burst(where, OrchardPalette.MedicCyan, 24, 7.5f);
                EngineEffects.SpawnShockwave(where, 14f, 160f, OrchardPalette.MedicCyan, OrchardPalette.FlameCore, 22, false);
                break;
            case OrchardCueKind.BrazierPurge:
                BattleEffects.Play("Wave", where, 0.85f, 0.25f);
                BattleEffects.Kick(where, 4.5f, 1200f);
                EngineEffects.SpawnShockwave(where, 18f, 260f, OrchardPalette.FlameMid, OrchardPalette.MedicCyan, 24, true);
                break;
            case OrchardCueKind.SkyRoar:
                BattleEffects.Play("Rift", where, 0.82f, -0.35f);
                BattleEffects.Kick(where, 5.5f, 1800f);
                break;
            case OrchardCueKind.AlliesDrop:
                BattleEffects.Play("Landing", where, 0.92f, -0.15f);
                BattleEffects.Play("Alarm", where, 0.65f, 0.1f);
                BattleEffects.Kick(where, 8.5f, 1750f);
                EngineEffects.SpawnShockwave(where, 28f, 290f, OrchardPalette.FlameMid, OrchardPalette.FlameCore, 28, true);
                break;
            case OrchardCueKind.FlamerOverload:
                BattleEffects.Play("Melta", where, 0.88f, -0.1f);
                BattleEffects.Kick(where, 7f, 1600f);
                BattleEffects.Burst(where, OrchardPalette.FlameMid, 28, 9f);
                EngineEffects.SpawnShockwave(where, 16f, 210f, OrchardPalette.FlameMid, OrchardPalette.FlameCore, 22, false);
                break;
            case OrchardCueKind.CollapseBurst:
                BattleEffects.Play("Split", where, 0.84f, -0.25f);
                BattleEffects.Kick(where, 6.5f, 1600f);
                EngineEffects.SpawnDebris(where, 20, 4f, 11f, OrchardPalette.GlassMid, OrchardPalette.FlameCore, -6f);
                EngineEffects.SpawnShockwave(where, 18f, 240f, OrchardPalette.FlameCore, OrchardPalette.GlassLight, 26, false);
                break;
            case OrchardCueKind.VictoryFanfare:
                BattleEffects.Play("Honours", where, 0.85f, 0f);
                BattleEffects.Burst(where, Color.Gold, 36, 9.5f);
                break;
            case OrchardCueKind.AnnihilationSnap:
                BattleEffects.Play("Defeat", where, 0.92f, -0.25f);
                BattleEffects.Kick(where, 10f, 1900f);
                break;
        }
    }
}

/// <summary>
/// Tracks per-player Orchard Rot attrition, cleansing sanctuary timer, and Censer Relic bloom state.
/// Never leaves persistent visual or stat alterations once the encounter ends.
/// </summary>
public sealed class OrchardPlayer : ModPlayer
{
    public float Rot;
    public int CleansedTicks;
    public bool HasOrchardRelic;
    public int RelicBloomCooldown;
    public int RelicRingVisualTicks;

    public override void ResetEffects()
    {
        HasOrchardRelic = false;
    }

    public override void OnEnterWorld()
    {
        Rot = 0f;
        CleansedTicks = 0;
        RelicBloomCooldown = 0;
        RelicRingVisualTicks = 0;
    }

    public override void OnRespawn()
    {
        Rot = 0f;
        CleansedTicks = 90;
    }

    public override void PostUpdate()
    {
        if (CleansedTicks > 0) CleansedTicks--;
        if (RelicBloomCooldown > 0) RelicBloomCooldown--;
        if (RelicRingVisualTicks > 0) RelicRingVisualTicks--;

        var sys = OrchardSystem.Instance;
        if (!sys.Active || sys.Ending || Player.DistanceSQ(sys.Center) > OrchardSystem.ArenaRadius * OrchardSystem.ArenaRadius)
        {
            if (Rot > 0f) Rot = MathF.Max(0f, Rot - 4f);
        }
        else if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer
            && sys.Stage == OrchardStage.Combat && sys.Phase >= 3 && sys.BreathState == OrchardBreath.Inhale
            && !Player.dead && !Player.ghost)
        {
            Vector2 mawPull = sys.Center - new Vector2(0f, 340f);
            Vector2 toMaw = (mawPull - Player.Center).SafeNormalize(-Vector2.UnitY);
            Player.velocity += toMaw * 0.14f;
        }

        // Relic combat loop: periodic Symbiotic Cleanse Bloom when near hostile targets
        if (HasOrchardRelic && RelicBloomCooldown <= 0 && !Player.dead && !Player.ghost)
        {
            if (HasNearbyHostile(560f))
                TriggerRelicBloom();
        }
    }

    public override void PostUpdateEquips()
    {
        if (Rot >= 65f && OrchardSystem.Instance.Active)
        {
            // Mild recoverable max-life attrition at high Rot (capped at -18%, immediately vanishes upon cleansing)
            float frac = MathHelper.Clamp((Rot - 65f) / 35f, 0f, 1f);
            int penalty = (int)(Player.statLifeMax2 * 0.18f * frac);
            Player.statLifeMax2 = Math.Max(100, Player.statLifeMax2 - penalty);
            Player.moveSpeed -= 0.10f * frac;
        }

        if (CleansedTicks > 0 && OrchardSystem.Instance.Active)
        {
            Player.GetDamage(DamageClass.Generic) += 0.10f;
        }
    }

    public override void UpdateBadLifeRegen()
    {
        if (Rot < 30f || !OrchardSystem.Instance.Active) return;
        float t = MathHelper.Clamp((Rot - 30f) / 70f, 0f, 1f);
        if (Player.lifeRegen > 0) Player.lifeRegen = 0;
        Player.lifeRegenTime = 0;
        // Scales from 4 HP/s (lifeRegen -8) at 30 Rot to 14 HP/s (lifeRegen -28) at 100 Rot
        Player.lifeRegen -= (int)MathHelper.Lerp(8f, 28f, t);
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (HasOrchardRelic && RelicBloomCooldown <= 0 && Player.statLife < Player.statLifeMax2 * 0.72f)
            TriggerRelicBloom();
    }

    private bool HasNearbyHostile(float range)
    {
        float rSq = range * range;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.CanBeChasedBy() && !n.friendly && !n.immortal && n.DistanceSQ(Player.Center) <= rSq)
                return true;
        }
        return false;
    }

    private void TriggerRelicBloom()
    {
        RelicBloomCooldown = 720; // 12s cadence
        RelicRingVisualTicks = 28;

        // Cleanse common blight/fire debuffs + Orchard Rot
        Player.ClearBuff(BuffID.Poisoned);
        Player.ClearBuff(BuffID.Venom);
        Player.ClearBuff(BuffID.Bleeding);
        Player.ClearBuff(BuffID.OnFire);
        Player.ClearBuff(BuffID.CursedInferno);
        Rot = MathF.Max(0f, Rot - 25f);

        int heal = Math.Min(28, Player.statLifeMax2 - Player.statLife);
        if (heal > 0)
        {
            Player.statLife += heal;
            if (Player.whoAmI == Main.myPlayer) Player.HealEffect(heal);
        }

        if (Player.whoAmI == Main.myPlayer)
        {
            float dmgMult = Math.Max(1f, Player.GetTotalDamage(DamageClass.Generic).ApplyTo(1f));
            int boltDmg = (int)(115f * dmgMult);
            int projType = ModContent.ProjectileType<OrchardRelicBolt>();
            for (int i = 0; i < 3; i++)
            {
                float ang = -MathHelper.PiOver2 + (i - 1) * 0.75f;
                Projectile.NewProjectile(Player.GetSource_FromThis("wh40k_orchard_relic"),
                    Player.Center, ang.ToRotationVector2() * 9.5f, projType, boltDmg, 3.5f, Player.whoAmI);
            }
            BattleEffects.Play("Shield", Player.Center, 0.55f, 0.25f);
            BattleEffects.Burst(Player.Center, OrchardPalette.MedicCyan, 14, 5f);
        }
    }
}

/// <summary>
/// Tracks the Orchard Relic's brief Scorched Sap vulnerability debuff on hit NPCs.
/// </summary>
public sealed class OrchardGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;
    internal int ScorchedSapTicks;

    public override void ResetEffects(NPC npc)
    {
        if (ScorchedSapTicks > 0) ScorchedSapTicks--;
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (ScorchedSapTicks > 0)
            modifiers.FinalDamage *= 1.08f;
    }
}

public sealed class OrchardBlightBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/ChainsawBleed";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.buffNoSave[Type] = true;
        BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
    }

    public override bool PreDraw(SpriteBatch spriteBatch, int buffIndex, ref BuffDrawParams drawParams)
    {
        Vector2 p = drawParams.Position;
        Color c = drawParams.DrawColor;
        OrchardPx.ScreenRect(spriteBatch, p.X, p.Y, 32f, 32f, OrchardPalette.Ink * (c.A / 255f), 2f);
        OrchardPx.ScreenRect(spriteBatch, p.X + 2f, p.Y + 2f, 28f, 28f, OrchardPalette.BlightDark * (c.A / 255f), 2f);
        OrchardPx.ScreenRect(spriteBatch, p.X + 6f, p.Y + 6f, 20f, 20f, OrchardPalette.BlightMid * (c.A / 255f), 2f);
        // Faceless spore calyx icon
        OrchardPx.ScreenRect(spriteBatch, p.X + 10f, p.Y + 8f, 12f, 14f, OrchardPalette.Ink * (c.A / 255f), 2f);
        OrchardPx.ScreenRect(spriteBatch, p.X + 12f, p.Y + 10f, 8f, 10f, OrchardPalette.DangerAmber * (c.A / 255f), 2f);
        OrchardPx.ScreenRect(spriteBatch, p.X + 14f, p.Y + 4f, 4f, 4f, OrchardPalette.BlightBright * (c.A / 255f), 2f);
        OrchardPx.ScreenRect(spriteBatch, p.X + 6f, p.Y + 22f, 6f, 4f, OrchardPalette.BlightBright * (c.A / 255f), 2f);
        OrchardPx.ScreenRect(spriteBatch, p.X + 20f, p.Y + 22f, 6f, 4f, OrchardPalette.BlightBright * (c.A / 255f), 2f);
        return false;
    }
}

public sealed class OrchardCleansedBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
    }

    public override bool PreDraw(SpriteBatch spriteBatch, int buffIndex, ref BuffDrawParams drawParams)
    {
        Vector2 p = drawParams.Position;
        Color c = drawParams.DrawColor;
        OrchardPx.ScreenRect(spriteBatch, p.X, p.Y, 32f, 32f, OrchardPalette.Ink * (c.A / 255f), 2f);
        OrchardPx.ScreenRect(spriteBatch, p.X + 2f, p.Y + 2f, 28f, 28f, OrchardPalette.MedicDeep * (c.A / 255f), 2f);
        // Purifying flame + apothecary cross
        OrchardPx.ScreenRect(spriteBatch, p.X + 12f, p.Y + 6f, 8f, 20f, OrchardPalette.MedicCyan * (c.A / 255f), 2f);
        OrchardPx.ScreenRect(spriteBatch, p.X + 6f, p.Y + 12f, 20f, 8f, OrchardPalette.MedicCyan * (c.A / 255f), 2f);
        OrchardPx.ScreenRect(spriteBatch, p.X + 14f, p.Y + 10f, 4f, 12f, OrchardPalette.FlameCore * (c.A / 255f), 2f);
        OrchardPx.ScreenRect(spriteBatch, p.X + 10f, p.Y + 14f, 12f, 4f, OrchardPalette.FlameCore * (c.A / 255f), 2f);
        return false;
    }
}
