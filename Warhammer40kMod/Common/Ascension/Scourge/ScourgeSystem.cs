using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.NPCs.Bosses;
using Warhammer40kMod.Content.NPCs.Legions;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Module Scourge (Channel 12): Enhanced playable set-piece boss arenas for the existing
/// Bloodthirster (Crucible of Iron &amp; Gore, Win bit 2) and Great Unclean One (Garden of Blighted Spires, Win bit 3).
/// Server-authoritative state machine with zero tile modification, strict ownership cleanup,
/// 10s repeating-skippable intros, 3-stage HP escalation, environmental ultimate counters, and animated defeats.
/// </summary>
public sealed class ScourgeSystem : Expedition
{
    public static ScourgeSystem Instance => ModContent.GetInstance<ScourgeSystem>();

    public override int Channel => 12;
    public override bool IsBattle => Active;

    // Encounter constants
    public const int WinBitBlood = 2;
    public const int WinBitDecay = 3;
    internal const int ArenaRadius = 1560;
    internal const int WithdrawLimit = 420;       // 7s away timer
    internal const int DuelTimeLimit = 9 * 60 * 60;
    internal const int BloodIntroTicks = 600;     // 10.0s
    internal const int DecayIntroTicks = 630;     // 10.5s
    internal const int DefeatTicks = 240;         // 4.0s animated defeat
    internal const int WithdrawTicks = 150;       // 2.5s clean withdrawal curtain
    internal const int BloodUltTelegraph = 165;   // 2.75s counter window
    internal const int DecayUltTelegraph = 175;   // 2.92s counter window
    internal const int BloodUltExecute = 78;
    internal const int DecayUltExecute = 86;
    internal const int BloodBreachTicks = 180;    // 3.0s punish window
    internal const int DecayBreachTicks = 186;    // 3.1s punish window

    // Sub-packet opcodes (Server -> Client via Conquest.Packet(Channel))
    private const byte OpSnapshot = 0;
    private const byte OpClearShots = 1;
    private const byte OpCue = 2;

    internal const byte CueBridgeCollapse = 1;
    internal const byte CueTowerSwell = 2;
    internal const byte CueQuenchCounter = 3;
    internal const byte CuePurgeCounter = 4;
    internal const byte CueUltSlam = 5;
    internal const byte CueUltDeluge = 6;
    internal const byte CueBossDefeat = 7;

    public ScourgeState State { get; private set; }
    public bool Active => State.Arena != ScourgeArena.None;
    public bool Ending => State.Phase is ScourgePhase.Defeat or ScourgePhase.Withdraw;
    internal ushort Mark { get; private set; }
    internal int Away { get; private set; }

    private int _host = -1;
    private int _nextUltTick;
    private int _nextAmbientTick;
    private int _nextAddTick;
    private bool _taughtCounter;
    private readonly HashSet<string> _participants = new(StringComparer.Ordinal);

    internal static Color BloodAccent => new(255, 86, 46);
    internal static Color BloodCounter => new(108, 232, 255);
    internal static Color DecayAccent => new(182, 238, 62);
    internal static Color DecayCounter => new(255, 194, 68);
    internal Color Accent => State.Arena == ScourgeArena.Blood ? BloodAccent : DecayAccent;
    internal Color CounterColor => State.Arena == ScourgeArena.Blood ? BloodCounter : DecayCounter;

    internal static int WinBit(ScourgeArena arena) => arena == ScourgeArena.Blood ? WinBitBlood : WinBitDecay;
    internal int IntroDuration => State.Arena == ScourgeArena.Blood ? BloodIntroTicks : DecayIntroTicks;
    internal int UltTelegraphDuration => State.Arena == ScourgeArena.Blood ? BloodUltTelegraph : DecayUltTelegraph;
    internal int UltExecuteDuration => State.Arena == ScourgeArena.Blood ? BloodUltExecute : DecayUltExecute;

    internal static bool Living(Player p) => p is { active: true, dead: false, ghost: false };
    internal bool Nearby(Player p) => Active && Living(p) && p.DistanceSQ(State.Center) < ArenaRadius * ArenaRadius;

    internal bool IsOwnedEntity(NPC n) => Active && Mark != 0 && n is { active: true }
        && (n.GetGlobalNPC<ScourgeOrigin>().Mark == Mark || n.GetGlobalNPC<BattleOrigin>().Wave == Mark);

    internal bool IsOwnedBoss(NPC n) => Active && State.Phase == ScourgePhase.Duel
        && n is { active: true, boss: true } && n.whoAmI == State.BossIndex && IsOwnedEntity(n);

    internal NPC Boss => (uint)State.BossIndex < Main.maxNPCs
        && Main.npc[State.BossIndex] is { active: true, boss: true } n && IsOwnedEntity(n) ? n : null;

    internal NPC CounterNode => (uint)State.CounterNodeIndex < Main.maxNPCs
        && Main.npc[State.CounterNodeIndex] is { active: true } n
        && n.ModNPC is ScourgeCounterNode && IsOwnedEntity(n) ? n : null;

    internal Vector2 CounterPosition => State.CounterSide < 0
        ? State.Left - new Vector2(0f, 34f)
        : State.Right - new Vector2(0f, 34f);

    private void ResetEncounter()
    {
        State = default;
        _host = -1;
        Away = 0;
        _nextUltTick = 0;
        _nextAmbientTick = 0;
        _nextAddTick = 0;
        _taughtCounter = false;
        _participants.Clear();
    }

    public override void ClearWorld()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && Mark != 0)
            CleanupOwned(Mark);
        ResetEncounter();
        Mark = 0;
    }

    public override void OnWorldUnload() => ClearWorld();

    // =========================================================================
    // Atlas Status & Expedition Server Handle (Channel 12)
    // =========================================================================

    public override string Status(Player p, int value)
    {
        var requested = value == 1 ? ScourgeArena.Decay : ScourgeArena.Blood;
        if (Active && State.Arena == requested)
        {
            return State.Phase switch
            {
                ScourgePhase.Intro => Words.Text("Ascension.Scourge.StatusIntro"),
                ScourgePhase.Duel when State.UltPhase == ScourgeUltPhase.Telegraph =>
                    Words.Text(requested == ScourgeArena.Blood
                        ? "Ascension.Scourge.StatusCounterBlood"
                        : "Ascension.Scourge.StatusCounterDecay"),
                ScourgePhase.Duel when State.Breach > 0 => Words.Text("Ascension.Scourge.StatusBreach"),
                ScourgePhase.Duel => Words.Text("Ascension.Scourge.StatusDuel", State.Stage),
                ScourgePhase.Defeat => Words.Text("Ascension.Scourge.StatusVictory"),
                _ => Words.Text("Ascension.Scourge.StatusWithdraw")
            };
        }
        if (!Crusade.World.HasWon(Front.Rift))
            return Words.Text("Ascension.Scourge.StatusLocked");
        if (Mobilization.CommanderRequirement(value==1?1:0) is { } gate)
            return Words.Text(gate);
        return Conquest.Won(WinBit(requested))
            ? Words.Text("Ascension.Scourge.StatusCleared")
            : Words.Text("Ascension.Scourge.StatusReady");
    }

    public override void Handle(Player p, int action, int value, Vector2 aim)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Living(p)) return;

        // Action 1: Clean host/defender withdrawal
        if (action == 1)
        {
            if (!Active || Ending) return;
            if (p.whoAmI != _host && !Nearby(p)) return;
            Finish(won: false, customWithdrawKey: "Ascension.Scourge.ManualWithdraw");
            return;
        }

        // Action 0: Begin (value 0 = Blood, value 1 = Decay) or repeat-skip intro when previously won
        if (action != 0 || value is not (0 or 1)) return;
        var requested = value == 0 ? ScourgeArena.Blood : ScourgeArena.Decay;

        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Scourge.NotClean", Color.Orange);
            return;
        }

        // Repeat-skip intro when this encounter is already in Intro and world has cleared this arena once
        if (Active)
        {
            if (State.Arena == requested && State.Phase == ScourgePhase.Intro && Nearby(p)
                && (p.whoAmI == _host || !((uint)_host < Main.maxPlayers && Nearby(Main.player[_host])))
                && Conquest.Won(WinBit(requested)))
            {
                Words.Announce("Ascension.Scourge.Skipped", Accent);
                BeginDuel(p);
                return;
            }
            Words.Tell(p, "Ascension.Scourge.Busy", Color.Orange);
            return;
        }

        if (Conquest.Busy)
        {
            Words.Tell(p, "Ascension.Scourge.Busy", Color.Orange);
            return;
        }

        if (!Crusade.World.HasWon(Front.Rift))
        {
            Words.Tell(p, "Ascension.Scourge.NeedRift", Color.Orange);
            return;
        }

        if (Mobilization.CommanderRequirement(value) is { } gate)
        {
            Words.Tell(p,gate,Color.Orange);
            return;
        }
        if (!p.ZoneOverworldHeight || !Crusade.Ground(p.Bottom, out Vector2 center, 26, 48)
            || !WorldGen.InWorld((int)center.X / 16, (int)center.Y / 16, 56)
            || !FindFlank(center, -1, out Vector2 left) || !FindFlank(center, 1, out Vector2 right))
        {
            Words.Tell(p, "Ascension.Scourge.Site", Color.Orange);
            return;
        }

        ResetEncounter();
        // Dedicated range 0x4000..0x7FFF avoids Crusade (1..0x3FFF) and ChapterWorld (0x8000..0xFFFF).
        Mark = (ushort)(0x4000 | ((Mark + 1) & 0x3FFF));
        _host = p.whoAmI;
        RecordNearbyParticipants(center);

        State = new ScourgeState(
            Arena: requested,
            Phase: ScourgePhase.Intro,
            Tick: 0,
            Age: 0,
            Center: center,
            Left: left,
            Right: right,
            BossIndex: -1,
            Stage: 1,
            UltPhase: ScourgeUltPhase.None,
            UltTick: 0,
            CounterSide: -1,
            CounterNodeIndex: -1,
            Breach: 0,
            MiasmaArmor: 0,
            DeathPos: center - new Vector2(0f, 80f),
            DeathFacing: 1,
            Fade: 0f);

        Words.Announce(requested == ScourgeArena.Blood
            ? "Ascension.Scourge.BloodBegin"
            : "Ascension.Scourge.DecayBegin", Accent);

        if (Conquest.Won(WinBit(requested)))
            Words.Tell(p, "Ascension.Scourge.CanSkip", Color.Silver);

        BroadcastSnapshot();
    }

    private static bool FindFlank(Vector2 center, int side, out Vector2 ground)
    {
        foreach (int offset in new[] { 312, 280, 344, 248, 376, 216, 408, 184 })
        {
            if (Crusade.Ground(center + new Vector2(side * offset, 0f), out ground, 40, 88, 10, 10)
                && Collision.CanHitLine(center - Vector2.UnitY * 46f, 2, 2, ground - Vector2.UnitY * 46f, 2, 2))
                return true;
        }
        ground = default;
        return false;
    }

    private Player NearestDefender(Vector2 pos)
    {
        Player best = null;
        float bestSq = float.MaxValue;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!Nearby(p)) continue;
            float sq = p.DistanceSQ(pos);
            if (sq < bestSq)
            {
                bestSq = sq;
                best = p;
            }
        }
        return best;
    }

    private void RecordNearbyParticipants(Vector2 center)
    {
        foreach (Player p in Main.ActivePlayers)
        {
            if (p.active && !p.ghost && p.DistanceSQ(center) < ArenaRadius * ArenaRadius && Conquest.Clean(p))
                _participants.Add(p.name);
        }
    }

    // =========================================================================
    // Phase Transitions: Duel Start, Escalation, Ultimates, Counterplay, Defeat
    // =========================================================================

    private void BeginDuel(Player target)
    {
        bool blood = State.Arena == ScourgeArena.Blood;
        int bossType = blood ? ModContent.NPCType<Bloodthirster>() : ModContent.NPCType<GreatUncleanOne>();
        Vector2 spawnPos = State.Center + (blood ? new Vector2(0f, -210f) : new Vector2(0f, -76f));

        int idx = NPC.NewNPC(new EntitySource_WorldEvent("wh40k_scourge"),
            (int)spawnPos.X, (int)spawnPos.Y, bossType, Target: target.whoAmI);
        if ((uint)idx >= Main.maxNPCs)
        {
            Finish(won: false);
            return;
        }

        NPC boss = Main.npc[idx];
        var bOrigin = boss.GetGlobalNPC<BattleOrigin>();
        bOrigin.Wave = Mark;
        bOrigin.Test = false;
        boss.GetGlobalNPC<ScourgeOrigin>().Mark = Mark;

        float hpScale = blood ? 1.55f : 1.60f;
        boss.life = boss.lifeMax = Math.Max(1, (int)Math.Round(boss.lifeMax * hpScale));
        boss.netUpdate = true;

        State = State with
        {
            Phase = ScourgePhase.Duel,
            Tick = 0,
            BossIndex = idx,
            Stage = 1,
            UltPhase = ScourgeUltPhase.None,
            UltTick = 0,
            CounterSide = -1,
            CounterNodeIndex = -1,
            Breach = 0,
            MiasmaArmor = 0
        };

        _nextUltTick = blood ? 420 : 450; // First ultimate ~7–7.5s into duel
        _nextAmbientTick = 120;
        _nextAddTick = 260;

        Words.Announce(blood ? "Ascension.Scourge.BloodDuel" : "Ascension.Scourge.DecayDuel", Accent);
        BroadcastSnapshot();
    }

    internal void OnBossSlain(NPC boss)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active || State.Phase != ScourgePhase.Duel) return;
        if (!IsOwnedBoss(boss)) return;

        State = State with
        {
            DeathPos = boss.Center,
            DeathFacing = (sbyte)(boss.direction >= 0 ? 1 : -1)
        };
        Finish(won: true, skipNpcIndex: boss.whoAmI);
    }

    internal void OnCounterNodeTriggered(NPC node)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active || State.Phase != ScourgePhase.Duel) return;
        if (State.UltPhase != ScourgeUltPhase.Telegraph || node.whoAmI != State.CounterNodeIndex) return;

        bool blood = State.Arena == ScourgeArena.Blood;
        NPC boss = Boss;
        Vector2 originPos = CounterPosition;

        // Remove the node cleanly without triggering death loot
        if (node.active) BattleOrigin.Remove(node);

        // Cancel owned hostile projectiles immediately
        ClearOwnedProjectiles(Mark);

        if (boss != null)
        {
            // Thermal-shock / Cauterize backlash chunk (~4% of max HP, capped safely so it never auto-kills at 1 HP)
            int shockDmg = Math.Clamp((int)(boss.lifeMax * 0.04f), 250, Math.Max(1, boss.life - 1));
            if (boss.life > 1)
            {
                var hit = boss.CalculateHitInfo(shockDmg, Math.Sign(boss.Center.X - originPos.X), false, 0f);
                hit.Damage = Math.Min(hit.Damage, boss.life - 1);
                boss.StrikeNPC(hit, noPlayerInteraction: true);
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendStrikeNPC(boss, hit);
            }
            boss.velocity = Vector2.Zero;
            boss.netUpdate = true;
        }

        // In Decay arena, Promethium Backdraft also incinerates every owned BlightBud so boss loses its heal!
        if (!blood)
        {
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.ModNPC is BlightBud && IsOwnedEntity(n))
                    BattleOrigin.Remove(n);
            }
        }

        State = State with
        {
            UltPhase = ScourgeUltPhase.Countered,
            UltTick = 0,
            CounterNodeIndex = -1,
            Breach = blood ? BloodBreachTicks : DecayBreachTicks,
            MiasmaArmor = 0
        };

        _nextUltTick = State.Tick + NextUltInterval();

        Words.Announce(blood ? "Ascension.Scourge.BloodCountered" : "Ascension.Scourge.DecayCountered", CounterColor);
        BroadcastCue(blood ? CueQuenchCounter : CuePurgeCounter, originPos);
        BroadcastSnapshot();
    }

    private int NextUltInterval()
    {
        bool blood = State.Arena == ScourgeArena.Blood;
        return State.Stage switch
        {
            1 => blood ? 840 : 870,
            2 => blood ? 720 : 750,
            _ => blood ? 600 : 630
        };
    }

    private void Finish(bool won, string customWithdrawKey = null, int skipNpcIndex = -1)
    {
        if (!Active || Ending) return;

        bool blood = State.Arena == ScourgeArena.Blood;
        ushort oldMark = Mark;
        CleanupOwned(oldMark, skipNpcIndex);

        if (won)
        {
            // Verify at least one clean defender was involved before granting permanent win bit / reward
            RecordNearbyParticipants(State.Center);
            bool anyClean = false;
            int rewardType = blood
                ? ModContent.ItemType<ScourgeFurnaceCleaver>()
                : ModContent.ItemType<ScourgeBlightCenser>();

            foreach (Player p in Main.ActivePlayers)
            {
                if (!p.active || p.ghost) continue;
                bool inZone = p.DistanceSQ(State.Center) < (ArenaRadius + 300) * (ArenaRadius + 300);
                if (!inZone && !_participants.Contains(p.name)) continue;
                if (p.dead ? !_participants.Contains(p.name) : !Conquest.Clean(p)) continue;
                anyClean = true;
                Conquest.Give(p, rewardType, 1);
            }

            if (anyClean)
            {
                Conquest.Win(WinBit(State.Arena), State.DeathPos);
                Words.Announce(blood ? "Ascension.Scourge.BloodWon" : "Ascension.Scourge.DecayWon", Color.Gold);
            }
            BroadcastCue(CueBossDefeat, State.DeathPos);
        }
        else
        {
            Words.Announce(customWithdrawKey ?? "Ascension.Scourge.Withdraw", Color.LightSalmon);
        }

        Away = 0;
        State = State with
        {
            Phase = won ? ScourgePhase.Defeat : ScourgePhase.Withdraw,
            Tick = 0,
            BossIndex = -1,
            CounterNodeIndex = -1,
            UltPhase = ScourgeUltPhase.None,
            UltTick = 0,
            Breach = 0,
            MiasmaArmor = 0
        };

        BroadcastSnapshot();
    }

    // =========================================================================
    // Strict Ownership Cleanup (Never touches unrelated NPCs or Projectiles)
    // =========================================================================

    private void CleanupOwned(ushort mark, int skipNpcIndex = -1)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || mark == 0) return;

        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.whoAmI == skipNpcIndex) continue;
            if (n.GetGlobalNPC<ScourgeOrigin>().Mark == mark || n.GetGlobalNPC<BattleOrigin>().Wave == mark)
                BattleOrigin.Remove(n);
        }
        ClearOwnedProjectiles(mark);
    }

    internal void ClearOwnedProjectiles(ushort mark)
    {
        if (mark == 0) return;
        CancelLocalShots(mark);
        if (Main.netMode == NetmodeID.Server)
        {
            ModPacket pkt = Conquest.Packet(Channel);
            pkt.Write(OpClearShots);
            pkt.Write(mark);
            pkt.Send();
        }
    }

    private static void CancelLocalShots(ushort mark)
    {
        if (mark == 0) return;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            bool owned = (p.TryGetGlobalProjectile<ScourgeShotOrigin>(out var sTag) && sTag.Mark == mark)
                || (p.TryGetGlobalProjectile<ShotOrigin>(out var oTag) && oTag.Wave == mark);
            if (!owned) continue;

            if (p.TryGetGlobalProjectile<ScourgeShotOrigin>(out var sc)) sc.Canceled = true;
            if (p.TryGetGlobalProjectile<ShotOrigin>(out var so)) so.Canceled = true;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.KillProjectile, number: p.identity, number2: p.owner);
            p.Kill();
        }
    }

    // =========================================================================
    // Simulation Update Loop
    // =========================================================================

    internal static ScourgeState AdvanceLocal(ScourgeState s)
    {
        int age = s.Age + 1;
        int tick = s.Tick + 1;
        int endLen = s.Phase == ScourgePhase.Defeat ? DefeatTicks : WithdrawTicks;
        float fade = s.Phase is ScourgePhase.Defeat or ScourgePhase.Withdraw
            ? Math.Clamp((endLen - tick) / 72f, 0f, 1f)
            : Math.Min(1f, age / 45f);
        int breach = Math.Max(0, s.Breach - 1);
        int ultTick = s.UltPhase != ScourgeUltPhase.None ? s.UltTick + 1 : 0;
        return s with
        {
            Tick = tick,
            Age = age,
            Breach = breach,
            UltTick = ultTick,
            Fade = fade
        };
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || !Active) return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (Away == 0 || Ending)
                State = AdvanceLocal(State);
            return;
        }

        // Ending curtains (animated Defeat or clean Withdraw)
        if (Ending)
        {
            State = AdvanceLocal(State);
            int limit = State.Phase == ScourgePhase.Defeat ? DefeatTicks : WithdrawTicks;
            if (State.Tick >= limit)
            {
                ResetEncounter();
                BroadcastSnapshot();
            }
            return;
        }

        // Reject mid-fight debug/cheat activation cleanly
        foreach (Player pl in Main.ActivePlayers)
        {
            if (Living(pl) && pl.DistanceSQ(State.Center) < ArenaRadius * ArenaRadius && !Conquest.Clean(pl))
            {
                Finish(won: false, customWithdrawKey: "Ascension.Scourge.DebugAbort");
                return;
            }
        }

        Player defender = NearestDefender(State.Center);
        if (defender == null)
        {
            if (++Away >= WithdrawLimit)
            {
                Finish(won: false);
                return;
            }
            if (Away == 1)
                Words.Announce("Ascension.Scourge.AwayWarn", Color.Orange);
            if (Away % 20 == 1)
                BroadcastSnapshot();
            return;
        }

        bool returned = Away != 0;
        Away = 0;
        RecordNearbyParticipants(State.Center);
        State = AdvanceLocal(State);
        if (returned) BroadcastSnapshot();

        switch (State.Phase)
        {
            case ScourgePhase.Intro:
                UpdateIntro(defender);
                break;
            case ScourgePhase.Duel:
                UpdateDuel(defender);
                break;
        }

        int syncPeriod = State.UltPhase == ScourgeUltPhase.Telegraph ? 8 : 24;
        if (State.Tick % syncPeriod == 0)
            BroadcastSnapshot();
    }

    private void UpdateIntro(Player defender)
    {
        if (State.Tick >= IntroDuration)
            BeginDuel(defender);
    }

    private void UpdateDuel(Player defender)
    {
        NPC boss = Boss;
        if (boss == null || State.Tick >= DuelTimeLimit)
        {
            Finish(won: false);
            return;
        }

        bool blood = State.Arena == ScourgeArena.Blood;

        // 1. Staged Escalation as HP drops (Stage 1: >65%, Stage 2: 65..30%, Stage 3: <30%)
        float hp = boss.life / (float)Math.Max(1, boss.lifeMax);
        byte desiredStage = hp <= 0.30f ? (byte)3 : hp <= 0.65f ? (byte)2 : (byte)1;
        if (desiredStage > State.Stage)
        {
            State = State with { Stage = desiredStage };
            if (blood)
            {
                Words.Announce(desiredStage == 2 ? "Ascension.Scourge.BloodStage2" : "Ascension.Scourge.BloodStage3", BloodAccent);
                BroadcastCue(CueBridgeCollapse, State.Center);
                SpawnStageVanguard(defender, blood: true, count: desiredStage == 2 ? 1 : 2);
            }
            else
            {
                Words.Announce(desiredStage == 2 ? "Ascension.Scourge.DecayStage2" : "Ascension.Scourge.DecayStage3", DecayAccent);
                BroadcastCue(CueTowerSwell, State.Center);
                SpawnStageVanguard(defender, blood: false, count: desiredStage == 2 ? 2 : 3);
            }
            BroadcastSnapshot();
        }

        // 2. Keep Decay miasma armor ticking down smoothly
        if (State.MiasmaArmor > 0)
            State = State with { MiasmaArmor = State.MiasmaArmor - 1 };

        // 3. Ultimate & Environmental Counter State Machine
        switch (State.UltPhase)
        {
            case ScourgeUltPhase.None:
                if (State.Breach == 0 && State.Tick >= _nextUltTick)
                    StartUltimate(defender, boss);
                else
                    UpdateAmbientHazards(defender, boss);
                break;

            case ScourgeUltPhase.Telegraph:
                // Safety: if counter node disappeared without callback, treat as countered
                if (CounterNode == null && State.UltTick > 2)
                {
                    State = State with { CounterNodeIndex = -1 };
                    break;
                }
                if (State.UltTick >= UltTelegraphDuration)
                    ExecuteUltimate(boss);
                break;

            case ScourgeUltPhase.Execute:
                TickUltimateExecution(defender, boss);
                if (State.UltTick >= UltExecuteDuration)
                {
                    State = State with { UltPhase = ScourgeUltPhase.None, UltTick = 0 };
                    _nextUltTick = State.Tick + NextUltInterval();
                    BroadcastSnapshot();
                }
                break;

            case ScourgeUltPhase.Countered:
                if (State.Breach <= 0)
                {
                    State = State with { UltPhase = ScourgeUltPhase.None, UltTick = 0 };
                    BroadcastSnapshot();
                }
                break;
        }

        // 4. Periodic light flank reinforcement in Stages 2 & 3 (strictly capped to prevent spam)
        if (State.Stage >= 2 && State.UltPhase == ScourgeUltPhase.None && State.Breach == 0 && State.Tick >= _nextAddTick)
        {
            _nextAddTick = State.Tick + (State.Stage >= 3 ? 520 : 680);
            SpawnStageVanguard(defender, blood, count: 1);
        }
    }

    private void StartUltimate(Player defender, NPC boss)
    {
        bool blood = State.Arena == ScourgeArena.Blood;
        // Alternate sides, keeping the counter station reachable and interesting
        sbyte side = State.CounterSide < 0 ? (sbyte)1 : (sbyte)-1;
        Vector2 nodePos = (side < 0 ? State.Left : State.Right) - new Vector2(0f, 34f);

        int nodeIdx = NPC.NewNPC(new EntitySource_WorldEvent("wh40k_scourge"),
            (int)nodePos.X, (int)nodePos.Y, ModContent.NPCType<ScourgeCounterNode>(),
            ai0: blood ? 0f : 1f, ai1: side, Target: defender.whoAmI);

        if ((uint)nodeIdx < Main.maxNPCs)
        {
            NPC node = Main.npc[nodeIdx];
            node.Center = nodePos;
            node.GetGlobalNPC<BattleOrigin>().Wave = Mark;
            node.GetGlobalNPC<ScourgeOrigin>().Mark = Mark;
            node.netUpdate = true;
        }
        else
        {
            nodeIdx = -1;
        }

        State = State with
        {
            UltPhase = ScourgeUltPhase.Telegraph,
            UltTick = 0,
            CounterSide = side,
            CounterNodeIndex = nodeIdx
        };

        if (!_taughtCounter)
        {
            _taughtCounter = true;
            Words.Announce(blood ? "Ascension.Scourge.BloodUltWarn" : "Ascension.Scourge.DecayUltWarn", CounterColor);
        }
        BroadcastSnapshot();
    }

    private void ExecuteUltimate(NPC boss)
    {
        bool blood = State.Arena == ScourgeArena.Blood;
        if (CounterNode is { active: true } node)
            BattleOrigin.Remove(node);

        State = State with
        {
            UltPhase = ScourgeUltPhase.Execute,
            UltTick = 0,
            CounterNodeIndex = -1,
            MiasmaArmor = blood ? 0 : 300 // Unpurged towers harden Decay boss briefly
        };

        BroadcastCue(blood ? CueUltSlam : CueUltDeluge, boss.Center);
        BroadcastSnapshot();
    }

    private void TickUltimateExecution(Player defender, NPC boss)
    {
        bool blood = State.Arena == ScourgeArena.Blood;
        int dmg = State.Stage >= 3 ? 34 : State.Stage == 2 ? 29 : 25;

        if (blood)
        {
            // Molten Bridge Sweep: outward twin ground slag-waves + overhead falling embers
            if (State.UltTick == 6)
            {
                Vector2 groundCenter = State.Center - new Vector2(0f, 14f);
                for (int dir = -1; dir <= 1; dir += 2)
                {
                    SpawnHazard(boss, groundCenter, new Vector2(dir * (7.2f + State.Stage * 0.9f), 0f),
                        ScourgeHazardKind.SlagWave, dmg, State.Stage);
                }
            }
            if (State.UltTick is 16 or 34 or 52)
            {
                int drops = State.Stage >= 3 ? 5 : 4;
                for (int i = 0; i < drops; i++)
                {
                    float frac = (i / (float)(drops - 1)) * 2f - 1f;
                    float x = State.Center.X + frac * 420f + Main.rand.NextFloat(-36f, 36f);
                    Vector2 top = new(x, State.Center.Y - 360f);
                    SpawnHazard(boss, top, new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), 4.2f + State.Stage * 0.5f),
                        ScourgeHazardKind.MoltenCinder, dmg - 3, State.Stage);
                }
            }
        }
        else
        {
            // Septic Spore Tide: rolling low miasma billows from both breathing towers + high bile rain
            if (State.UltTick is 6 or 32)
            {
                SpawnHazard(boss, State.Left - new Vector2(0f, 24f), new Vector2(5.4f + State.Stage * 0.6f, 0f),
                    ScourgeHazardKind.SporeBillow, dmg, State.Stage);
                SpawnHazard(boss, State.Right - new Vector2(0f, 24f), new Vector2(-(5.4f + State.Stage * 0.6f), 0f),
                    ScourgeHazardKind.SporeBillow, dmg, State.Stage);
            }
            if (State.UltTick is 20 or 48)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 belfry = (side < 0 ? State.Left : State.Right) - new Vector2(0f, 230f);
                    for (int k = 0; k < (State.Stage >= 3 ? 3 : 2); k++)
                    {
                        float vx = -side * (2.6f + k * 2.1f) + Main.rand.NextFloat(-0.7f, 0.7f);
                        SpawnHazard(boss, belfry, new Vector2(vx, -2.5f - k * 0.7f),
                            ScourgeHazardKind.BileDrop, dmg - 4, State.Stage);
                    }
                }
            }
        }
    }

    private void UpdateAmbientHazards(Player defender, NPC boss)
    {
        if (State.Breach > 0 || State.Tick < _nextAmbientTick) return;
        bool blood = State.Arena == ScourgeArena.Blood;
        int period = State.Stage switch { 1 => 210, 2 => 165, _ => 130 };
        _nextAmbientTick = State.Tick + period;
        int dmg = State.Stage >= 3 ? 27 : 22;

        if (blood)
        {
            // Overhead furnace bridge drips a pair of telegraphed molten cinders near the bridge spans
            int count = State.Stage >= 3 ? 3 : 2;
            for (int i = 0; i < count; i++)
            {
                float x = MathHelper.Lerp(State.Left.X, State.Right.X, (i + 0.5f) / count) + Main.rand.NextFloat(-70f, 70f);
                SpawnHazard(boss, new Vector2(x, State.Center.Y - 340f),
                    new Vector2(Main.rand.NextFloat(-0.4f, 0.4f), 3.6f),
                    ScourgeHazardKind.MoltenCinder, dmg, State.Stage);
            }
        }
        else
        {
            // Breathing tower exhales a slow drifting bile globule from left or right belfry
            bool leftSide = (State.Tick / period & 1) == 0;
            Vector2 belfry = (leftSide ? State.Left : State.Right) - new Vector2(0f, 215f);
            Vector2 toTarget = (defender.Center - belfry).SafeNormalize(Vector2.UnitX * (leftSide ? 1 : -1));
            SpawnHazard(boss, belfry, toTarget * (4.2f + State.Stage * 0.45f) - new Vector2(0f, 1.8f),
                ScourgeHazardKind.BileDrop, dmg, State.Stage);
        }
    }

    private void SpawnHazard(NPC boss, Vector2 pos, Vector2 vel, ScourgeHazardKind kind, int damage, int stage)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        int id = Projectile.NewProjectile(boss.GetSource_FromAI(), pos, vel,
            ModContent.ProjectileType<ScourgeHazardProj>(), damage, 1f, Main.myPlayer,
            (float)kind, stage);
        if ((uint)id < Main.maxProjectiles)
        {
            Projectile proj = Main.projectile[id];
            if (proj.TryGetGlobalProjectile<ScourgeShotOrigin>(out var sTag)) sTag.Mark = Mark;
            if (proj.TryGetGlobalProjectile<ShotOrigin>(out var oTag)) oTag.Wave = Mark;
            proj.netUpdate = true;
        }
    }

    private void SpawnStageVanguard(Player target, bool blood, int count)
    {
        int existing = 0;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (IsOwnedEntity(n) && !n.boss && n.ModNPC is not ScourgeCounterNode && n.ModNPC is not BlightBud)
                existing++;
        }
        int cap = State.Stage >= 3 ? 4 : 3;
        int toSpawn = Math.Min(count, cap - existing);
        for (int i = 0; i < toSpawn; i++)
        {
            Vector2 basePt = (i & 1) == 0 ? State.Left : State.Right;
            Vector2 at = basePt + new Vector2((i & 1) == 0 ? -40f : 40f, 0f);
            if (!Crusade.Ground(at, out Vector2 floor, 40, 56, 8, 12)) floor = basePt;
            int type = blood
                ? ModContent.NPCType<Berserker>()
                : (i == 0 ? ModContent.NPCType<PlagueMarine>() : ModContent.NPCType<Nurgling>());
            int id = NPC.NewNPC(new EntitySource_WorldEvent("wh40k_scourge"), (int)floor.X, (int)floor.Y, type, Target: target.whoAmI);
            if ((uint)id >= Main.maxNPCs) continue;
            NPC n = Main.npc[id];
            n.Bottom = floor;
            n.value = 0;
            var bo = n.GetGlobalNPC<BattleOrigin>();
            bo.Wave = Mark;
            bo.Master = (byte)(State.BossIndex + 1);
            n.GetGlobalNPC<ScourgeOrigin>().Mark = Mark;
            n.netUpdate = true;
        }
    }

    // =========================================================================
    // Server -> Client Synchronization (Conquest.Packet + World NetSend/NetReceive)
    // =========================================================================

    private void BroadcastSnapshot()
    {
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket pkt = Conquest.Packet(Channel);
        pkt.Write(OpSnapshot);
        WriteSnapshot(pkt);
        pkt.Send();
    }

    private void BroadcastCue(byte cueId, Vector2 pos)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            ScourgeEffects.HandleCue(cueId, pos);
            return;
        }
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket pkt = Conquest.Packet(Channel);
        pkt.Write(OpCue);
        pkt.Write(Mark);
        pkt.Write(cueId);
        pkt.Write(pos.X);
        pkt.Write(pos.Y);
        pkt.Send();
    }

    public override void Read(BinaryReader reader)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        byte op = reader.ReadByte();
        switch (op)
        {
            case OpSnapshot:
                ReadSnapshot(reader);
                break;
            case OpClearShots:
                CancelLocalShots(reader.ReadUInt16());
                break;
            case OpCue:
                ushort mark = reader.ReadUInt16();
                byte cueId = reader.ReadByte();
                Vector2 pos = new(reader.ReadSingle(), reader.ReadSingle());
                if (mark == Mark)
                    ScourgeEffects.HandleCue(cueId, pos);
                break;
        }
    }

    public override void NetSend(BinaryWriter writer) => WriteSnapshot(writer);
    public override void NetReceive(BinaryReader reader) => ReadSnapshot(reader);

    private void WriteSnapshot(BinaryWriter w)
    {
        var s = State;
        w.Write(Mark);
        w.Write((byte)s.Arena);
        if (s.Arena == ScourgeArena.None) return;

        w.Write((byte)s.Phase);
        w.Write(s.Tick);
        w.Write(s.Age);
        WriteVec(w, s.Center);
        WriteVec(w, s.Left);
        WriteVec(w, s.Right);
        w.Write((short)s.BossIndex);
        w.Write(s.Stage);
        w.Write((byte)s.UltPhase);
        w.Write((short)Math.Clamp(s.UltTick, 0, short.MaxValue));
        w.Write(s.CounterSide);
        w.Write((short)s.CounterNodeIndex);
        w.Write((short)Math.Clamp(s.Breach, 0, short.MaxValue));
        w.Write((short)Math.Clamp(s.MiasmaArmor, 0, short.MaxValue));
        WriteVec(w, s.DeathPos);
        w.Write(s.DeathFacing);
        w.Write(s.Fade);
        w.Write((ushort)Math.Clamp(Away, 0, ushort.MaxValue));
    }

    private void ReadSnapshot(BinaryReader r)
    {
        ushort mark = r.ReadUInt16();
        var arena = (ScourgeArena)r.ReadByte();
        if (arena == ScourgeArena.None)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                Mark = mark;
                State = default;
                Away = 0;
            }
            return;
        }

        var phase = (ScourgePhase)r.ReadByte();
        int tick = r.ReadInt32();
        int age = r.ReadInt32();
        Vector2 center = ReadVec(r);
        Vector2 left = ReadVec(r);
        Vector2 right = ReadVec(r);
        int bossIdx = r.ReadInt16();
        byte stage = r.ReadByte();
        var ultPhase = (ScourgeUltPhase)r.ReadByte();
        int ultTick = r.ReadInt16();
        sbyte counterSide = r.ReadSByte();
        int counterIdx = r.ReadInt16();
        int breach = r.ReadInt16();
        int miasma = r.ReadInt16();
        Vector2 deathPos = ReadVec(r);
        sbyte deathFacing = r.ReadSByte();
        float fade = r.ReadSingle();
        int away = r.ReadUInt16();

        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        Mark = mark;
        Away = away;
        State = new ScourgeState(
            arena, phase, tick, age, center, left, right, bossIdx, stage,
            ultPhase, ultTick, counterSide, counterIdx, breach, miasma,
            deathPos, deathFacing, fade);
    }

    private static void WriteVec(BinaryWriter w, Vector2 v) { w.Write(v.X); w.Write(v.Y); }
    private static Vector2 ReadVec(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle());
}
