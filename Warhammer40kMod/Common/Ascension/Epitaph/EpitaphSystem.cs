using System;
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

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Channel 13 Expedition: two independent cinematic commander arenas around the existing
/// KeeperOfSecrets (Sonic Temple, bit 4, Rift front gate) and NecronOverlord (Necropolis Tomb,
/// bit 5, Dynasty front gate).
/// </summary>
public sealed class EpitaphSystem : Expedition
{
    public const int SonicTempleBit = 4;
    public const int TombBit = 5;

    public const float ArenaRadius = 1560f;
    public const int WithdrawalTicks = 420;       // 7s outside-arena withdrawal grace
    public const int DuelTimeLimit = 8 * 60 * 60; // 8 minutes hard safety limit

    // Sonic Temple Resonance Wave counter-rhythm constants
    public const int SonicBeatTicks = 66;         // ~1.10s per rhythmic beat
    public const int SonicWindowStart = 38;       // Golden counter window: ticks 38..65 (0.45s)
    public const float SonicPadRadius = 96f;
    public const float SonicActionRadius = 148f;

    // Tomb Spatial Gate & Reanimation constants
    public const int TombChannelTicks = 230;      // ~3.83s to shatter/overload open gates
    public const float TombOverloadRadius = 76f;
    public const float TombActionRadius = 148f;

    public static EpitaphSystem Instance => ModContent.GetInstance<EpitaphSystem>();

    public override int Channel => 13;
    public override bool IsBattle => Active;

    public EpitaphScene Scene { get; private set; }
    public bool Active => Scene.Active;
    public bool Ending => Scene.Ending;

    internal static readonly Color SonicMagenta = new(255, 108, 204);
    internal static readonly Color SonicGold = new(246, 214, 118);
    internal static readonly Color TombEmerald = new(118, 255, 110);
    internal static readonly Color TombGold = new(236, 218, 122);

    internal Color Accent => Scene.IsTomb ? TombEmerald : SonicMagenta;

    private ushort _markCounter;
    private int _host = -1;
    private int _nextUltTick;
    private int _ultCycle;
    private int _beatChoirNpc = -1;
    private bool _beatCountered;
    private bool _slain;
    private Vector2 _slainPos;
    private sbyte _slainFacing = 1;
    private readonly int[] _gateOverload = new int[4];

    private static bool Authority => Main.netMode != NetmodeID.MultiplayerClient;
    private static bool Living(Player p) => p is { active: true, dead: false, ghost: false };

    internal bool Nearby(Player p) => Active && Living(p) && p.DistanceSQ(Scene.Center) <= ArenaRadius * ArenaRadius;

    internal bool Ours(NPC n) => Active && Scene.Mark != 0 && n != null && n.active
        && n.GetGlobalNPC<BattleOrigin>().Wave == Scene.Mark;

    internal bool IsOurBoss(NPC n) => Active && Scene.Phase == EpitaphPhase.Duel
        && n != null && n.active && n.boss && n.whoAmI == Scene.BossIndex && Ours(n);

    internal NPC Boss => (uint)Scene.BossIndex < Main.maxNPCs
        && Main.npc[Scene.BossIndex] is { active: true, boss: true } n && Ours(n) ? n : null;

    internal int StageTransitionLockTicks
    {
        get
        {
            if (Scene.Phase != EpitaphPhase.Duel) return 0;
            if (Scene.Stage == 2 && Scene.CollapseTick is > 0 and < 58) return 58 - Scene.CollapseTick;
            if (Scene.Stage == 3 && Scene.Stage3Tick is > 0 and < 46) return 46 - Scene.Stage3Tick;
            return 0;
        }
    }

    private void ResetEncounter()
    {
        Scene = default;
        _host = -1;
        _nextUltTick = 0;
        _ultCycle = 0;
        _beatChoirNpc = -1;
        _beatCountered = false;
        _slain = false;
        _slainPos = default;
        _slainFacing = 1;
        Array.Clear(_gateOverload);
    }

    public override void ClearWorld()
    {
        base.ClearWorld();
        ResetEncounter();
        _markCounter = 0;
    }

    public override void OnWorldUnload()
    {
        base.OnWorldUnload();
        ResetEncounter();
        _markCounter = 0;
    }

    public override void NetSend(BinaryWriter writer)
    {
        base.NetSend(writer);
        Scene.Write(writer);
    }

    public override void NetReceive(BinaryReader reader)
    {
        base.NetReceive(reader);
        Scene = EpitaphScene.Read(reader);
    }

    public override void Read(BinaryReader r)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        Scene = EpitaphScene.Read(r);
    }

    private void Sync()
    {
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket p = Conquest.Packet(Channel);
        Scene.Write(p);
        p.Send();
    }

    private Player Nearest(Vector2 pos, out int count)
    {
        Player closest = null;
        count = 0;
        float best = float.MaxValue;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!Nearby(p)) continue;
            count++;
            float d = p.DistanceSQ(pos);
            if (d >= best) continue;
            best = d;
            closest = p;
        }
        return closest;
    }

    private static bool FindPost(Vector2 center, int side, out Vector2 ground)
    {
        foreach (int offset in new[] { 300, 264, 336, 228, 372, 196, 404, 168 })
        {
            if (Crusade.Ground(center + new Vector2(side * offset, 0f), out ground, 38, 88, 9, 10)
                && Collision.CanHitLine(center - Vector2.UnitY * 44f, 2, 2, ground - Vector2.UnitY * 44f, 2, 2))
                return true;
        }
        ground = default;
        return false;
    }

    // =========================================================================
    // Atlas Status & Channel 13 Server Dispatch
    // =========================================================================

    public override string Status(Player p, int value)
    {
        EpitaphArena target = value == 1 ? EpitaphArena.Tomb : EpitaphArena.SonicTemple;
        bool isTomb = target == EpitaphArena.Tomb;

        if (Active)
        {
            if (Scene.Arena != target)
                return Words.Text("Ascension.Epitaph.StatusOtherActive");

            return Scene.Phase switch
            {
                EpitaphPhase.Intro => Conquest.Won(isTomb ? TombBit : SonicTempleBit)
                    ? Words.Text("Ascension.Epitaph.StatusIntroSkip")
                    : Words.Text("Ascension.Epitaph.StatusIntro"),
                EpitaphPhase.Duel when Scene.BreachTick > 0 => Words.Text("Ascension.Epitaph.StatusBreach"),
                EpitaphPhase.Duel when Scene.UltState == EpitaphUltState.Active =>
                    Words.Text(isTomb ? "Ascension.Epitaph.StatusTombUlt" : "Ascension.Epitaph.StatusSonicUlt"),
                EpitaphPhase.Duel => Words.Text("Ascension.Epitaph.StatusDuel", Scene.Stage),
                EpitaphPhase.Victory => Words.Text("Ascension.Epitaph.StatusVictory"),
                _ => Words.Text("Ascension.Epitaph.StatusRetreat")
            };
        }

        Front gate = isTomb ? Front.Dynasty : Front.Rift;
        if (!Crusade.World.HasWon(gate))
            return Words.Text(isTomb ? "Ascension.Epitaph.GateDynasty" : "Ascension.Epitaph.GateRift");

        if (Mobilization.CommanderRequirement(isTomb?3:2) is { } needed)
            return Words.Text(needed);
        if (Conquest.Won(isTomb ? TombBit : SonicTempleBit))
            return Words.Text("Ascension.Epitaph.StatusCleared");

        return Words.Text("Ascension.Epitaph.StatusReady");
    }

    public override void Handle(Player p, int action, int value, Vector2 aim)
    {
        if (!Authority || p == null || !Living(p)) return;

        if (action == 2)
        {
            if (!Active || Ending || !Nearby(p)) return;
            if (p.whoAmI != _host && _host >= 0 && Nearby(Main.player[_host])) return;
            Finish(false);
            return;
        }

        // Action 1: Combat-compatible manual counter / replay intro skip
        if (action == 1)
        {
            HandleManualInteract(p);
            return;
        }

        if (action != 0) return;

        EpitaphArena arena = value switch
        {
            0 => EpitaphArena.SonicTemple,
            1 => EpitaphArena.Tomb,
            _ => EpitaphArena.None
        };
        if (arena == EpitaphArena.None) return;

        // Replay intro skip: re-invoking action 0 with the same arena during Intro skips directly to Duel
        if (Active && Scene.Arena == arena && Scene.Phase == EpitaphPhase.Intro && Nearby(p))
        {
            TrySkipIntro(p);
            return;
        }

        StartArena(p, arena);
    }

    private void TrySkipIntro(Player p)
    {
        if (!Active || Scene.Phase != EpitaphPhase.Intro) return;
        int bit = Scene.IsTomb ? TombBit : SonicTempleBit;
        if (!Conquest.Won(bit))
        {
            Words.Tell(p, "Ascension.Epitaph.IntroFirstTime", Color.Silver);
            return;
        }
        if (p.whoAmI != _host && _host >= 0 && Main.player[_host] is { active: true } host && Nearby(host))
            return;

        Words.Announce("Ascension.Epitaph.IntroSkipped", Accent);
        BeginDuel(p);
    }

    private void HandleManualInteract(Player p)
    {
        if (!Active || !Nearby(p)) return;

        if (Scene.Phase == EpitaphPhase.Intro)
        {
            TrySkipIntro(p);
            return;
        }

        if (Scene.Phase != EpitaphPhase.Duel || Scene.UltState != EpitaphUltState.Active) return;

        if (Scene.IsSonic)
        {
            if (!_beatCountered && Scene.UltTick >= SonicWindowStart)
            {
                Vector2 pad = Scene.PadPosition(Scene.UltPad);
                if (p.DistanceSQ(pad - Vector2.UnitY * 28f) <= SonicActionRadius * SonicActionRadius)
                    RegisterSonicBeatHit(pad - Vector2.UnitY * 52f, p);
            }
            return;
        }

        // Tomb manual phase-severance pulse near any open gate
        int gateType = ModContent.NPCType<EpitaphTombGate>();
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type != gateType || !Ours(n)) continue;
            if (p.DistanceSQ(n.Center) <= TombActionRadius * TombActionRadius)
            {
                ShatterTombGate(n, p);
                break;
            }
        }
    }

    private void StartArena(Player p, EpitaphArena arena)
    {
        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Epitaph.NotEligible", Color.Orange);
            return;
        }

        if (Conquest.Busy || Active)
        {
            Words.Tell(p, "Ascension.Epitaph.Busy", Color.Orange);
            return;
        }

        bool isTomb = arena == EpitaphArena.Tomb;
        Front requiredFront = isTomb ? Front.Dynasty : Front.Rift;
        if (!Crusade.World.HasWon(requiredFront))
        {
            Words.Tell(p, isTomb ? "Ascension.Epitaph.NeedDynasty" : "Ascension.Epitaph.NeedRift", Color.Orange);
            return;
        }

        if (Mobilization.CommanderRequirement(isTomb?3:2) is { } needed)
        {
            Words.Tell(p,needed,Color.Orange);
            return;
        }
        if (!p.ZoneOverworldHeight
            || !Crusade.Ground(p.Bottom, out Vector2 center, 26, 48)
            || !WorldGen.InWorld((int)center.X / 16, (int)center.Y / 16, 56)
            || !FindPost(center, -1, out Vector2 left)
            || !FindPost(center, 1, out Vector2 right))
        {
            Words.Tell(p, "Ascension.Epitaph.NeedOpenSite", Color.Orange);
            return;
        }

        ResetEncounter();
        // Dedicated bit band 0x4000..0x7FFF (disjoint from Crusade 1..N and ChapterWorld 0x8000..0xFFFF)
        ushort mark = (ushort)(0x4000 | ((++_markCounter) & 0x3FFF));
        _host = p.whoAmI;
        Scene = new EpitaphScene(
            Arena: arena,
            Phase: EpitaphPhase.Intro,
            Mark: mark,
            Stage: 1,
            Tick: 0,
            Age: 0,
            Center: center,
            Left: left,
            Right: right,
            BossIndex: -1,
            Away: 0,
            CollapseTick: 0,
            Stage3Tick: 0,
            UltState: EpitaphUltState.Idle,
            UltTick: 0,
            UltBeat: 0,
            UltBeatMax: 0,
            UltHits: 0,
            UltPad: 1,
            UltHitMask: 0,
            BreachTick: 0,
            DefeatPos: center - Vector2.UnitY * 140f,
            DefeatFacing: 1,
            Fade: 0.02f);

        Words.Announce(isTomb ? "Ascension.Epitaph.TombIntro" : "Ascension.Epitaph.SonicIntro", Accent);
        if (Conquest.Won(isTomb ? TombBit : SonicTempleBit))
            Words.Tell(p, "Ascension.Epitaph.SkipHint", Color.Silver);
        Sync();
    }

    // =========================================================================
    // Duel Launch, Staged HP Escalation & Ultimate Counterplay
    // =========================================================================

    private void BeginDuel(Player p)
    {
        if (!Authority || !Active) return;

        bool isTomb = Scene.IsTomb;
        int bossType = isTomb ? ModContent.NPCType<NecronOverlord>() : ModContent.NPCType<KeeperOfSecrets>();
        Vector2 spawnAt = Scene.Center + new Vector2(0f, isTomb ? -156f : -178f);

        int id = NPC.NewNPC(new EntitySource_WorldEvent("wh40k_epitaph"),
            (int)spawnAt.X, (int)spawnAt.Y, bossType, Target: p.whoAmI);
        if ((uint)id >= Main.maxNPCs)
        {
            Finish(false);
            return;
        }

        NPC boss = Main.npc[id];
        var tag = boss.GetGlobalNPC<BattleOrigin>();
        tag.Wave = Scene.Mark;
        tag.Test = false;

        // Enhanced arena HP tuning distinct from normal field summons
        float hpMult = isTomb ? 1.60f : 1.55f;
        boss.life = boss.lifeMax = (int)Math.Round(boss.lifeMax * hpMult);
        boss.netUpdate = true;

        _ultCycle = 0;
        _nextUltTick = isTomb ? 230 : 210;
        _beatChoirNpc = -1;
        _beatCountered = false;
        Array.Clear(_gateOverload);

        Scene = Scene with
        {
            Phase = EpitaphPhase.Duel,
            Tick = 0,
            Stage = 1,
            BossIndex = id,
            CollapseTick = 0,
            Stage3Tick = 0,
            UltState = EpitaphUltState.Idle,
            UltTick = 0,
            UltBeat = 0,
            UltBeatMax = 0,
            UltHits = 0,
            UltHitMask = 0,
            BreachTick = 0
        };

        Words.Announce(isTomb ? "Ascension.Epitaph.TombDuelStart" : "Ascension.Epitaph.SonicDuelStart", Accent);
        Sync();
    }

    internal void OnBossSlain(NPC boss)
    {
        if (!Authority || !Active || Scene.Phase != EpitaphPhase.Duel || boss.whoAmI != Scene.BossIndex)
            return;

        _slain = true;
        _slainPos = boss.Center;
        _slainFacing = (sbyte)(boss.direction >= 0 ? 1 : -1);
    }

    private void EvaluateStageEscalation(NPC boss)
    {
        float hpRatio = boss.life / (float)Math.Max(1, boss.lifeMax);
        float stage2Threshold = Scene.IsTomb ? 0.62f : 0.65f;
        float stage3Threshold = Scene.IsTomb ? 0.28f : 0.30f;

        if (Scene.Stage == 1 && hpRatio <= stage2Threshold)
        {
            ClearArenaNodes();
            BattleOrigin.ClearFire(Scene.Mark, 0);
            Scene = Scene with
            {
                Stage = 2,
                CollapseTick = 1,
                UltState = EpitaphUltState.Idle,
                UltTick = 0,
                UltBeat = 0,
                UltHits = 0,
                UltHitMask = 0,
                BreachTick = 0
            };
            _nextUltTick = Scene.Tick + 135;
            boss.velocity *= 0.2f;
            boss.netUpdate = true;
            Words.Announce(Scene.IsTomb ? "Ascension.Epitaph.TombCollapse" : "Ascension.Epitaph.SonicCollapse", Accent);
            Sync();
        }
        else if (Scene.Stage == 2 && hpRatio <= stage3Threshold)
        {
            ClearArenaNodes();
            BattleOrigin.ClearFire(Scene.Mark, 0);
            Scene = Scene with
            {
                Stage = 3,
                Stage3Tick = 1,
                UltState = EpitaphUltState.Idle,
                UltTick = 0,
                UltBeat = 0,
                UltHits = 0,
                UltHitMask = 0,
                BreachTick = 0
            };
            _nextUltTick = Scene.Tick + 115;
            boss.velocity *= 0.2f;
            boss.netUpdate = true;
            Words.Announce(Scene.IsTomb ? "Ascension.Epitaph.TombFinale" : "Ascension.Epitaph.SonicFinale", Accent);
            Sync();
        }
    }

    // -------------------------------------------------------------------------
    // Sonic Temple Ultimate: 2- or 3-Beat Resonance Wave Counter Rhythm
    // -------------------------------------------------------------------------

    private void UpdateSonicDuel(NPC boss)
    {
        if (StageTransitionLockTicks > 0) return;

        if (Scene.BreachTick > 0)
            return;

        if (Scene.UltState == EpitaphUltState.Idle)
        {
            if (Scene.Tick >= _nextUltTick)
            {
                _ultCycle++;
                byte beats = Scene.Stage == 1 ? (byte)2 : (byte)3;
                byte firstPad = (byte)((_ultCycle + 1) % 3);
                Scene = Scene with
                {
                    UltState = EpitaphUltState.Active,
                    UltTick = 1,
                    UltBeat = 0,
                    UltBeatMax = beats,
                    UltHits = 0,
                    UltPad = firstPad,
                    UltHitMask = 0
                };
                _beatCountered = false;
                SpawnChoirNode(boss, firstPad);
                Words.Announce("Ascension.Epitaph.SonicUltWarn", SonicMagenta);
                Sync();
            }
            return;
        }

        if (Scene.UltState == EpitaphUltState.Detonate)
        {
            if (Scene.UltTick >= 32)
            {
                int cooldown = Scene.Stage == 1 ? 375 : Scene.Stage == 2 ? 320 : 275;
                _nextUltTick = Scene.Tick + cooldown;
                Scene = Scene with { UltState = EpitaphUltState.Idle, UltTick = 0 };
                Sync();
            }
            return;
        }

        // Active beat tick (already incremented by EpitaphScene.Advance)
        int beatTick = Scene.UltTick;

        // Natural positional counter check during golden window (ticks 38..65)
        if (!_beatCountered && beatTick >= SonicWindowStart)
        {
            Vector2 padPos = Scene.PadPosition(Scene.UltPad);
            foreach (Player pl in Main.ActivePlayers)
            {
                if (!Nearby(pl)) continue;
                if (pl.DistanceSQ(padPos - Vector2.UnitY * 26f) <= SonicPadRadius * SonicPadRadius)
                {
                    RegisterSonicBeatHit(padPos - Vector2.UnitY * 52f, pl);
                    break;
                }
            }
        }

        // End of current beat
        if (beatTick >= SonicBeatTicks)
        {
            RemoveChoirNode();

            if (!_beatCountered)
            {
                // Missed beat releases a sweeping harmonic wave from the boss
                FireSonicWaveArc(boss, Scene.Stage >= 3 ? 6 : 4, Scene.Stage >= 2 ? 7.6f : 6.4f);
            }

            byte nextBeat = (byte)(Scene.UltBeat + 1);
            if (nextBeat >= Scene.UltBeatMax)
            {
                ResolveSonicUltimate(boss);
            }
            else
            {
                byte nextPad = (byte)((Scene.UltPad + 1 + (_ultCycle % 2)) % 3);
                Scene = Scene with
                {
                    UltBeat = nextBeat,
                    UltTick = 1,
                    UltPad = nextPad
                };
                _beatCountered = false;
                SpawnChoirNode(boss, nextPad);
                Sync();
            }
        }
    }

    private void SpawnChoirNode(NPC boss, byte padIndex)
    {
        RemoveChoirNode();
        Vector2 at = Scene.PadPosition(padIndex) - Vector2.UnitY * 68f;
        if (!WorldGen.InWorld((int)at.X / 16, (int)at.Y / 16, 12)) return;

        int id = NPC.NewNPC(boss.GetSource_FromAI(), (int)at.X, (int)at.Y,
            ModContent.NPCType<EpitaphChoirNode>(), ai0: Scene.Mark, ai1: padIndex);
        if ((uint)id >= Main.maxNPCs) return;

        NPC n = Main.npc[id];
        var tag = n.GetGlobalNPC<BattleOrigin>();
        tag.Wave = Scene.Mark;
        tag.Master = (byte)(boss.whoAmI + 1);
        n.value = 0;
        n.netUpdate = true;
        _beatChoirNpc = id;
    }

    private void RemoveChoirNode()
    {
        if ((uint)_beatChoirNpc < Main.maxNPCs)
        {
            NPC n = Main.npc[_beatChoirNpc];
            if (n.active && n.type == ModContent.NPCType<EpitaphChoirNode>() && Ours(n))
                BattleOrigin.Remove(n);
        }
        _beatChoirNpc = -1;
    }

    internal void RegisterSonicBeatHit(Vector2 at, Player actor)
    {
        if (!Authority || !Active || !Scene.IsSonic || Scene.Phase != EpitaphPhase.Duel
            || Scene.UltState != EpitaphUltState.Active || _beatCountered)
            return;

        _beatCountered = true;
        RemoveChoirNode();

        byte mask = (byte)(Scene.UltHitMask | (1 << Scene.UltBeat));
        byte hits = (byte)(Scene.UltHits + 1);
        Scene = Scene with { UltHits = hits, UltHitMask = mask };

        if (actor != null && Living(actor))
            actor.AddBuff(ModContent.BuffType<EpitaphCadenceBuff>(), 210);

        Sync();
    }

    private void ResolveSonicUltimate(NPC boss)
    {
        int required = Scene.UltBeatMax <= 2 ? 2 : 2;
        if (Scene.UltHits >= required)
        {
            TriggerBreach(boss, feedbackFraction: 0.042f);
            Words.Announce("Ascension.Epitaph.SonicBreach", SonicGold);
            int cooldown = Scene.Stage == 1 ? 390 : Scene.Stage == 2 ? 335 : 290;
            _nextUltTick = Scene.Tick + EpitaphScene.BreachDuration + cooldown;
        }
        else
        {
            // Crescendo shockwave: dodgeable radial resonance waves
            FireSonicWaveArc(boss, Scene.Stage >= 3 ? 10 : 8, Scene.Stage >= 2 ? 8.2f : 7.0f);
            Scene = Scene with { UltState = EpitaphUltState.Detonate, UltTick = 1 };
            Words.Announce("Ascension.Epitaph.SonicCrescendo", Color.LightSalmon);
            Sync();
        }
    }

    private void FireSonicWaveArc(NPC boss, int count, float speed)
    {
        if (!Authority) return;
        int projType = ModContent.ProjectileType<EpitaphResonanceWave>();
        int dmg = Scene.Stage >= 3 ? 34 : Scene.Stage == 2 ? 30 : 26;
        float baseAngle = Scene.Tick * 0.03f;
        for (int i = 0; i < count; i++)
        {
            float a = baseAngle + MathHelper.TwoPi * i / count;
            Vector2 vel = a.ToRotationVector2() * speed;
            int id = Projectile.NewProjectile(boss.GetSource_FromAI(), boss.Center, vel, projType, dmg, 1f,
                Main.myPlayer, Scene.Mark, Scene.Stage);
            if ((uint)id < Main.maxProjectiles)
            {
                var shot = Main.projectile[id].GetGlobalProjectile<ShotOrigin>();
                shot.Wave = Scene.Mark;
                shot.Master = (byte)(boss.whoAmI + 1);
            }
        }
    }

    // -------------------------------------------------------------------------
    // Necropolis Tomb Ultimate: Spatial Gates & Reanimation Protocol
    // -------------------------------------------------------------------------

    private void UpdateTombDuel(NPC boss)
    {
        if (StageTransitionLockTicks > 0) return;

        if (Scene.BreachTick > 0)
            return;

        if (Scene.UltState == EpitaphUltState.Idle)
        {
            if (Scene.Tick >= _nextUltTick)
            {
                _ultCycle++;
                byte gateCount = Scene.Stage == 1 ? (byte)1 : (byte)2;
                Array.Clear(_gateOverload);
                SpawnTombGates(boss, gateCount);

                Scene = Scene with
                {
                    UltState = EpitaphUltState.Active,
                    UltTick = 1,
                    UltBeat = 0,
                    UltBeatMax = gateCount,
                    UltHits = 0,
                    UltPad = (byte)(_ultCycle % 3),
                    UltHitMask = 0
                };
                Words.Announce("Ascension.Epitaph.TombUltWarn", TombEmerald);
                Sync();
            }
            return;
        }

        if (Scene.UltState == EpitaphUltState.Detonate)
        {
            if (Scene.UltTick >= 32)
            {
                int cooldown = Scene.Stage == 1 ? 400 : Scene.Stage == 2 ? 345 : 300;
                _nextUltTick = Scene.Tick + cooldown;
                Scene = Scene with { UltState = EpitaphUltState.Idle, UltTick = 0 };
                Sync();
            }
            return;
        }

        // Active Spatial Gate channeling tick (already incremented by EpitaphScene.Advance)
        int t = Scene.UltTick;

        int gateType = ModContent.NPCType<EpitaphTombGate>();
        int remaining = 0;

        foreach (NPC g in Main.ActiveNPCs)
        {
            if (g.type != gateType || !Ours(g)) continue;
            remaining++;
            int slot = Math.Clamp((int)g.ai[1], 0, 3);

            // Natural proximity overload counterplay (stand near the gate's glyph for 30 ticks)
            bool playerNear = false;
            Player nearPlayer = null;
            foreach (Player pl in Main.ActivePlayers)
            {
                if (!Nearby(pl)) continue;
                if (pl.DistanceSQ(g.Center) <= TombOverloadRadius * TombOverloadRadius)
                {
                    playerNear = true;
                    nearPlayer = pl;
                    break;
                }
            }
            if (playerNear)
            {
                if (++_gateOverload[slot] >= 30)
                {
                    ShatterTombGate(g, nearPlayer);
                    remaining--;
                    continue;
                }
            }
            else if (_gateOverload[slot] > 0)
            {
                _gateOverload[slot]--;
            }

            // Telegraphed crossfire gauss lance halfway through the channel
            if (t == 115 && boss.HasValidTarget)
            {
                Player target = Main.player[boss.target];
                Vector2 dir = (target.Center - g.Center).SafeNormalize(Vector2.UnitX);
                FireTombGateBeam(boss, g.Center, dir * 10.5f, Scene.Stage >= 2 ? 3 : 1, 0.16f);
            }
        }

        if (remaining <= 0)
        {
            // All Spatial Gates collapsed in time -> Phase Collapse Breach!
            TriggerBreach(boss, feedbackFraction: 0.045f);
            WeakenReanimationOrbs(boss);
            Words.Announce("Ascension.Epitaph.TombBreach", TombGold);
            int cooldown = Scene.Stage == 1 ? 410 : Scene.Stage == 2 ? 355 : 310;
            _nextUltTick = Scene.Tick + EpitaphScene.BreachDuration + cooldown;
            return;
        }

        // Channel completed -> Reanimation heal + dimensional gauss volley
        if (t >= TombChannelTicks)
        {
            int dmg = Scene.Stage >= 3 ? 35 : 30;
            foreach (NPC g in Main.ActiveNPCs)
            {
                if (g.type != gateType || !Ours(g)) continue;
                int rays = Scene.Stage >= 3 ? 6 : 5;
                for (int i = 0; i < rays; i++)
                {
                    float a = MathHelper.TwoPi * i / rays + t * 0.02f;
                    FireTombGateBeam(boss, g.Center, a.ToRotationVector2() * 9.2f, 1, 0f, dmg);
                }
                BattleOrigin.Remove(g);
            }

            // Reanimation Protocol restores a capped 5% HP and calls up to 2 Scarabs (hard cap 4)
            int heal = Math.Min((int)(boss.lifeMax * 0.05f), boss.lifeMax - boss.life);
            if (heal > 0)
            {
                boss.life += heal;
                boss.HealEffect(heal);
                boss.netUpdate = true;
            }
            SpawnEscortScarab(boss, Scene.Left - Vector2.UnitY * 84f);
            if (Scene.Stage >= 2)
                SpawnEscortScarab(boss, Scene.Right - Vector2.UnitY * 84f);

            Scene = Scene with { UltState = EpitaphUltState.Detonate, UltTick = 1 };
            Words.Announce("Ascension.Epitaph.TombReanimate", Color.GreenYellow);
            Sync();
        }
    }

    private void SpawnTombGates(NPC boss, int count)
    {
        ClearArenaNodes();
        Nearest(Scene.Center, out int party);
        int baseHp = Scene.Stage == 1 ? 360 : Scene.Stage == 2 ? 440 : 520;
        if (Main.netMode == NetmodeID.Server && !Main.expertMode && party > 1)
            baseHp = (int)Math.Round(baseHp * (1f + 0.35f * Math.Min(3, party - 1)));

        int gateType = ModContent.NPCType<EpitaphTombGate>();
        for (int i = 0; i < count; i++)
        {
            Vector2 anchor = count == 1
                ? ((_ultCycle % 2 == 0) ? Scene.Left : Scene.Right)
                : (i == 0 ? Scene.Left : Scene.Right);
            Vector2 pos = anchor - Vector2.UnitY * (96f + (i % 2) * 18f);
            if (!WorldGen.InWorld((int)pos.X / 16, (int)pos.Y / 16, 12)) continue;

            int id = NPC.NewNPC(boss.GetSource_FromAI(), (int)pos.X, (int)pos.Y,
                gateType, ai0: Scene.Mark, ai1: i);
            if ((uint)id >= Main.maxNPCs) continue;

            NPC g = Main.npc[id];
            g.life = g.lifeMax = baseHp;
            var tag = g.GetGlobalNPC<BattleOrigin>();
            tag.Wave = Scene.Mark;
            tag.Master = (byte)(boss.whoAmI + 1);
            g.value = 0;
            g.netUpdate = true;
        }
    }

    private void ShatterTombGate(NPC gate, Player actor)
    {
        if (!Authority || gate == null || !gate.active || !Ours(gate)) return;
        BattleOrigin.Remove(gate);
        OnTombGateDestroyed(gate.Center, actor);
    }

    internal void OnTombGateDestroyed(Vector2 at, Player actor)
    {
        if (!Authority || !Active || !Scene.IsTomb || Scene.Phase != EpitaphPhase.Duel
            || Scene.UltState != EpitaphUltState.Active)
            return;

        byte hits = (byte)Math.Min(Scene.UltBeatMax, Scene.UltHits + 1);
        Scene = Scene with { UltHits = hits };

        if (actor != null && Living(actor))
            actor.AddBuff(ModContent.BuffType<EpitaphCadenceBuff>(), 210);

        Sync();
    }

    private void WeakenReanimationOrbs(NPC boss)
    {
        int orbType = ModContent.NPCType<ReanimationOrb>();
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type != orbType || !Ours(n) || n.GetGlobalNPC<BattleOrigin>().Master != boss.whoAmI + 1)
                continue;
            int chunk = Math.Max(1, (int)(n.lifeMax * 0.35f));
            n.life = Math.Max(1, n.life - chunk);
            n.netUpdate = true;
        }
    }

    private void SpawnEscortScarab(NPC boss, Vector2 at)
    {
        if (!Authority || !WorldGen.InWorld((int)at.X / 16, (int)at.Y / 16, 12)) return;
        int scarabType = ModContent.NPCType<Scarab>();
        int current = 0;
        foreach (NPC n in Main.ActiveNPCs)
            if (n.type == scarabType && Ours(n)) current++;
        if (current >= 4) return;

        int id = NPC.NewNPC(boss.GetSource_FromAI(), (int)at.X, (int)at.Y, scarabType, Target: boss.target);
        if ((uint)id >= Main.maxNPCs) return;
        NPC s = Main.npc[id];
        var tag = s.GetGlobalNPC<BattleOrigin>();
        tag.Wave = Scene.Mark;
        tag.Master = (byte)(boss.whoAmI + 1);
        s.value = 0;
        s.netUpdate = true;
    }

    private void FireTombGateBeam(NPC boss, Vector2 origin, Vector2 velocity, int count, float spread, int damage = 0)
    {
        if (!Authority) return;
        int projType = ModContent.ProjectileType<EpitaphGateBeam>();
        int dmg = damage > 0 ? damage : (Scene.Stage >= 3 ? 33 : 28);
        for (int i = 0; i < count; i++)
        {
            Vector2 v = velocity.RotatedBy((i - (count - 1) * 0.5f) * spread);
            int id = Projectile.NewProjectile(boss.GetSource_FromAI(), origin, v, projType, dmg, 1f,
                Main.myPlayer, Scene.Mark, Scene.Stage);
            if ((uint)id < Main.maxProjectiles)
            {
                var shot = Main.projectile[id].GetGlobalProjectile<ShotOrigin>();
                shot.Wave = Scene.Mark;
                shot.Master = (byte)(boss.whoAmI + 1);
            }
        }
    }

    // -------------------------------------------------------------------------
    // Shared Breach, Cleanup & Victory/Defeat Resolution
    // -------------------------------------------------------------------------

    private void TriggerBreach(NPC boss, float feedbackFraction)
    {
        ClearArenaNodes();
        BattleOrigin.ClearFire(Scene.Mark, boss.whoAmI + 1);

        int chunk = Math.Min((int)(boss.lifeMax * feedbackFraction), Math.Max(0, boss.life - 1));
        if (chunk > 0)
        {
            boss.life -= chunk;
            boss.netUpdate = true;
        }

        boss.velocity = Vector2.Zero;
        Scene = Scene with
        {
            UltState = EpitaphUltState.Idle,
            UltTick = 0,
            BreachTick = EpitaphScene.BreachDuration
        };
        Sync();
    }

    private void ClearArenaNodes()
    {
        if (!Authority || Scene.Mark == 0) return;
        int choirType = ModContent.NPCType<EpitaphChoirNode>();
        int gateType = ModContent.NPCType<EpitaphTombGate>();
        foreach (NPC n in Main.ActiveNPCs)
        {
            if ((n.type == choirType || n.type == gateType) && Ours(n))
                BattleOrigin.Remove(n);
        }
        _beatChoirNpc = -1;
    }

    private void Finish(bool won)
    {
        if (!Active || Ending) return;

        won &= !Conquest.Assisted;
        // Clean ONLY actors & projectiles tagged with this encounter's dedicated Mark
        ushort mark = Scene.Mark;
        BattleOrigin.Clear(wave: mark);

        if (won)
        {
            bool isTomb = Scene.IsTomb;
            int bit = isTomb ? TombBit : SonicTempleBit;
            Conquest.Win(bit, Scene.Center);

            int rewardType = isTomb
                ? ModContent.ItemType<EpitaphPhaseScythe>()
                : ModContent.ItemType<EpitaphSirenLyre>();

            bool anyRewarded = false;
            foreach (Player pl in Main.ActivePlayers)
            {
                if (!Nearby(pl) || !Conquest.Clean(pl)) continue;
                Conquest.Give(pl, rewardType, 1);
                anyRewarded = true;
            }
            if (!anyRewarded && (uint)_host < Main.maxPlayers && Main.player[_host] is { active: true } host && Conquest.Clean(host))
            {
                Conquest.Give(host, rewardType, 1);
            }

            Words.Announce(isTomb ? "Ascension.Epitaph.TombVictory" : "Ascension.Epitaph.SonicVictory", Color.Gold);
            Conquest.SyncWorld();
        }
        else
        {
            Words.Announce("Ascension.Epitaph.Retreat", Color.LightSalmon);
        }

        Scene = Scene with
        {
            Phase = won ? EpitaphPhase.Victory : EpitaphPhase.Lost,
            Tick = 0,
            BossIndex = -1,
            Away = 0,
            UltState = EpitaphUltState.Idle,
            UltTick = 0,
            BreachTick = 0,
            DefeatPos = won ? _slainPos : Scene.Center - Vector2.UnitY * 140f,
            DefeatFacing = _slainFacing
        };
        Sync();
    }

    // =========================================================================
    // Main Simulation Tick
    // =========================================================================

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || !Active) return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (Scene.Away == 0 || Ending)
                Scene = EpitaphScene.Advance(Scene);
            return;
        }

        if (Ending)
        {
            Scene = EpitaphScene.Advance(Scene);
            if (Scene.Tick >= Scene.EndLength)
            {
                ResetEncounter();
                Sync();
            }
            return;
        }

        if (_slain)
        {
            Finish(true);
            return;
        }

        Player nearest = Nearest(Scene.Center, out _);
        if (nearest == null)
        {
            int away = Scene.Away + 1;
            Scene = Scene with { Away = away };
            if (away >= WithdrawalTicks)
            {
                Finish(false);
                return;
            }
            if (away % 20 == 1) Sync();
            return;
        }

        bool returned = Scene.Away != 0;
        if (returned) Scene = Scene with { Away = 0 };
        Scene = EpitaphScene.Advance(Scene);
        if (returned) Sync();

        switch (Scene.Phase)
        {
            case EpitaphPhase.Intro:
                if (Scene.Tick >= Scene.IntroLength)
                    BeginDuel(nearest);
                else if (Scene.Tick % 24 == 0)
                    Sync();
                break;

            case EpitaphPhase.Duel:
                NPC boss = Boss;
                if (boss == null || Scene.Tick >= DuelTimeLimit)
                {
                    Finish(false);
                    return;
                }

                EvaluateStageEscalation(boss);
                if (Scene.IsSonic) UpdateSonicDuel(boss);
                else UpdateTombDuel(boss);

                int syncInterval = Scene.UltState == EpitaphUltState.Active ? 8 : 22;
                if (Scene.Tick % syncInterval == 0)
                    Sync();
                break;
        }
    }
}
