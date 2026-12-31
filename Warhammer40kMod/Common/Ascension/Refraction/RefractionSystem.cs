using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Chapters;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Channel 16 Expedition: Module Refraction (Crystal Space Final Avatar, Win Bit 10).
/// Requires original Chapter A (Vigil) victory: (ChapterWorld.World.Victories &amp; 1) != 0.
/// Authoritative on SP/Server; full snapshot sync via Expedition packet and ModSystem NetSend/NetReceive.
/// </summary>
public sealed class RefractionSystem : Expedition
{
    public const int ChannelId = 16;
    public const int WinBit = 10;

    internal const float ArenaRadius = 1720f;
    internal const int IntroDuration = 540;       // 9.0s staged playable entrance
    internal const int IntroBossSpawnTick = 430;  // boss materializes at ~7.2s
    internal const int TransitionDuration = 150;  // 2.5s phase transition theatre
    internal const int WithdrawalLimit = 420;     // 7.0s all-players-away withdrawal
    internal const int FightSafetyLimit = 12 * 60 * 60;
    internal const int OutroWonDuration = 240;
    internal const int OutroLostDuration = 180;
    internal const int FirstAnnihilationTicks = 38 * 60;
    internal const int RepeatAnnihilationTicks = 28 * 60;

    public static RefractionSystem Current => ModContent.GetInstance<RefractionSystem>();

    public RefractionSnapshot State { get; private set; }

    public override int Channel => ChannelId;
    public override bool IsBattle => State.Active;

    public static bool Unlocked => (ChapterWorld.World.Victories & 1) != 0;
    public static bool Cleared => Conquest.Won(WinBit);

    // Server-side transient state (not persisted)
    private int _host = -1;
    private int _nodeCooldown;
    private int _salvoCooldown;
    private int _skyBeamCooldown;
    private int _disruptorCooldown;
    private int _relayGraceTicks;
    private int _skyBeamPlayerCursor;
    private bool _bossDefeated;
    private bool _victoryAwarded;

    // Client-side high-water mark so network snapshots never duplicate one-shot audio/VFX cues
    private ushort _clientSerial;
    private RefractionStage _clientPrevStage;
    private int _clientPrevStageTick;
    private int _clientPrevSkyBeamTick;
    private int _clientPrevBreach;
    private int _clientPrevCounter;
    private int _clientPrevAnnih;

    public override void Load()
    {
        base.Load();
        ResetAll();
    }

    public override void Unload()
    {
        ResetAll();
        base.Unload();
    }

    public override void ClearWorld()
    {
        ResetAll();
        base.ClearWorld();
    }

    public override void OnWorldUnload()
    {
        ResetAll();
        base.OnWorldUnload();
    }

    private void ResetAll()
    {
        State = new RefractionSnapshot { BossIndex = -1, SkyBeamPlayer = -1 };
        _host = -1;
        _nodeCooldown = _salvoCooldown = _skyBeamCooldown = _disruptorCooldown = _relayGraceTicks = 0;
        _skyBeamPlayerCursor = 0;
        _bossDefeated = false;
        _victoryAwarded = false;
        _clientSerial = 0;
        _clientPrevStage = RefractionStage.Idle;
        _clientPrevStageTick = _clientPrevSkyBeamTick = _clientPrevBreach = _clientPrevCounter = _clientPrevAnnih = 0;
    }

    internal static bool IsEligible(Player p) => p is { active: true, dead: false, ghost: false };

    internal bool IsNearArena(Player p, float extraRadius = 0f)
    {
        if (!State.Active || !IsEligible(p)) return false;
        float r = ArenaRadius + extraRadius;
        return p.DistanceSQ(State.Anchor) <= r * r;
    }

    internal bool IsLocalInVisualRange()
    {
        if (Main.dedServ || Main.gameMenu || !State.Active) return false;
        Player p = Main.LocalPlayer;
        if (p == null || !p.active) return false;
        float r = ArenaRadius + 560f;
        return p.DistanceSQ(State.Anchor) <= r * r;
    }

    internal NPC ActiveBoss
    {
        get
        {
            int idx = State.BossIndex;
            if ((uint)idx >= Main.maxNPCs) return null;
            NPC n = Main.npc[idx];
            return n.active && n.ModNPC is RefractionAvatar av && av.EncounterSerial == State.Serial ? n : null;
        }
    }

    internal Player NearestParticipant(Vector2 from, out int count)
    {
        Player closest = null;
        count = 0;
        float best = float.MaxValue;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!IsNearArena(p)) continue;
            count++;
            float d = p.DistanceSQ(from);
            if (d < best)
            {
                best = d;
                closest = p;
            }
        }
        return closest;
    }

    // =========================================================================
    // Expedition Interface: Status, Handle, Sync, Read, NetSend/NetReceive
    // =========================================================================

    public override string Status(Player p, int value)
    {
        if (!Unlocked)
            return Words.Text("Ascension.Refraction.Status.Locked");

        if (!State.Active)
            return Words.Text(Cleared ? "Ascension.Refraction.Status.Cleared" : "Ascension.Refraction.Status.Ready");

        return State.Stage switch
        {
            RefractionStage.Intro => Words.Text("Ascension.Refraction.Status.Intro"),
            RefractionStage.Phase1 => Words.Text("Ascension.Refraction.Status.Phase1"),
            RefractionStage.Phase2 => Words.Text(State.PuzzleInverted
                ? "Ascension.Refraction.Status.Phase2Inverted"
                : "Ascension.Refraction.Status.Phase2"),
            RefractionStage.Phase3 => Words.Text("Ascension.Refraction.Status.Phase3"),
            RefractionStage.Phase4 => Words.Text(
                State.CounterFireTick > 0
                    ? "Ascension.Refraction.Status.Phase4Burn"
                    : "Ascension.Refraction.Status.Phase4",
                State.ChargedRelayCount,
                Math.Max(0, (State.AnnihilationTicks + 59) / 60)),
            RefractionStage.OutroWon => Words.Text("Ascension.Refraction.Status.Won"),
            _ => Words.Text("Ascension.Refraction.Status.Lost")
        };
    }

    public override void Handle(Player p, int action, int value, Vector2 aim)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !IsEligible(p)) return;
        var mp = p.GetModPlayer<RefractionPlayer>();

        switch (action)
        {
            case 0:
                if (mp.ActionCooldown > 0) return;
                mp.ActionCooldown = 18;
                HandleStartOrSkip(p);
                break;

            case 1:
                if (mp.FocusCooldown > 0)
                {
                    Words.Tell(p, "Ascension.Refraction.FocusCooldown", RefractionPalette.CrystalBright,
                        (mp.FocusCooldown + 59) / 60);
                    return;
                }
                HandleManualFocus(p, aim);
                break;

            case 2:
                if (mp.ActionCooldown > 0) return;
                mp.ActionCooldown = 30;
                if (State.Active && !State.Ending && (p.whoAmI == _host || IsNearArena(p)))
                {
                    Words.Tell(p, "Ascension.Refraction.WithdrawRequested", Color.Silver);
                    Finish(won: false);
                }
                break;
        }
    }

    private void HandleStartOrSkip(Player p)
    {
        if (State.Active)
        {
            // Repeat action 0 skips the staged entrance after prior victory
            if (State.Stage == RefractionStage.Intro && IsNearArena(p) && Cleared && State.StageTick < IntroBossSpawnTick - 12)
            {
                var s = State;
                s.StageTick = IntroBossSpawnTick - 12;
                State = s;
                Words.Announce("Ascension.Refraction.IntroSkipped", RefractionPalette.GoldBright);
                SyncNow();
                return;
            }
            Words.Tell(p, "Ascension.Refraction.AlreadyActive", Color.Orange);
            return;
        }

        if (!Unlocked)
        {
            Words.Tell(p, "Ascension.Refraction.NeedVigil", Color.Orange);
            return;
        }

        if (Conquest.Busy)
        {
            Words.Tell(p, "Ascension.Refraction.Busy", Color.Orange);
            return;
        }

        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Refraction.NotClean", Color.Orange);
            return;
        }

        if (!p.ZoneOverworldHeight || !Crusade.Ground(p.Bottom, out Vector2 anchor, 32, 56) ||
            !WorldGen.InWorld((int)(anchor.X / 16f), (int)(anchor.Y / 16f), 64))
        {
            Words.Tell(p, "Ascension.Refraction.BadSite", Color.Orange);
            return;
        }

        Vector2 left = FindFlankGround(anchor, -320f);
        Vector2 right = FindFlankGround(anchor, 320f);

        ushort nextSerial = (ushort)(State.Serial + 1);
        if (nextSerial == 0) nextSerial = 1;

        ResetAll();
        _host = p.whoAmI;
        State = new RefractionSnapshot
        {
            Serial = nextSerial,
            Stage = RefractionStage.Intro,
            StageTick = 0,
            TotalTick = 0,
            Anchor = anchor,
            LeftPillar = left,
            RightPillar = right,
            BossIndex = -1,
            SkyBeamPlayer = -1,
            SafeRadius = 112f,
            Fade = 0.02f
        };

        Words.Announce("Ascension.Refraction.AnnounceIntro", RefractionPalette.CrystalBright);
        if (Cleared)
            Words.Tell(p, "Ascension.Refraction.SkipHint", RefractionPalette.GoldBright);

        SyncNow();
    }

    private void HandleManualFocus(Player p, Vector2 aim)
    {
        if (!State.InCombat || !IsNearArena(p))
        {
            Words.Tell(p, "Ascension.Refraction.FocusIdle", Color.Silver);
            return;
        }

        var mp = p.GetModPlayer<RefractionPlayer>();
        if (!float.IsFinite(aim.X) || !float.IsFinite(aim.Y))
            aim = p.Center;

        // 1. Phase IV: surge nearest uncharged Allied Orbital Prism Pylon within 250px
        if (State.Stage == RefractionStage.Phase4 && State.CounterFireTick == 0)
        {
            int bestRelay = -1;
            float bestDist = 250f * 250f;
            for (int i = 0; i < 3; i++)
            {
                if (State.GetRelayCharge(i) >= 100f) continue;
                Vector2 pos = State.GetRelayPos(i);
                float d = Math.Min(p.Center.DistanceSQ(pos), aim.DistanceSQ(pos));
                if (p.Center.DistanceSQ(pos) <= 280f * 280f && d < bestDist)
                {
                    bestDist = d;
                    bestRelay = i;
                }
            }
            if (bestRelay >= 0)
            {
                var s = State;
                s.SetRelayCharge(bestRelay, s.GetRelayCharge(bestRelay) + 28f);
                State = s;
                mp.FocusCooldown = 180;
                Words.Tell(p, "Ascension.Refraction.FocusRelay", RefractionPalette.GoldBright, bestRelay + 1,
                    (int)s.GetRelayCharge(bestRelay));
                SyncNow();
                return;
            }
        }

        // 2. Phase III: bend an active locked/tracking Astrolabe Sky Beam through a nearby Prism Anchor
        if (State.Stage == RefractionStage.Phase3 && State.SkyBeamTick is >= 30 and <= 120 && State.AstrolabeStagger == 0)
        {
            Vector2 chosen = Vector2.Zero;
            if (p.Center.DistanceSQ(State.PrismAnchorA) <= 260f * 260f) chosen = State.PrismAnchorA;
            else if (p.Center.DistanceSQ(State.PrismAnchorB) <= 260f * 260f) chosen = State.PrismAnchorB;

            if (chosen != Vector2.Zero)
            {
                var s = State;
                s.SkyBeamTarget = chosen;
                s.SkyBeamTick = 120; // snap lock onto the Prism Anchor so next tick reflects cleanly!
                State = s;
                mp.FocusCooldown = 180;
                Words.Tell(p, "Ascension.Refraction.FocusBend", RefractionPalette.GoldBright);
                SyncNow();
                return;
            }
        }

        // 3. Any phase: shatter a nearby interactive crystal node (FoldNode, Keystone, or Disruptor)
        NPC targetNode = null;
        float bestNodeDist = 280f * 280f;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.ModNPC is not RefractionPrismNodeNpc node || node.EncounterSerial != State.Serial) continue;
            if (node.Kind == RefractionNodeKind.PrismAnchor) continue;
            float d = p.Center.DistanceSQ(n.Center);
            if (d < bestNodeDist)
            {
                bestNodeDist = d;
                targetNode = n;
            }
        }

        if (targetNode != null)
        {
            int burstDmg = Math.Max(targetNode.lifeMax / 2 + 10, 420);
            targetNode.SimpleStrikeNPC(burstDmg, p.direction, true, 0f);
            mp.FocusCooldown = 180;
            Words.Tell(p, "Ascension.Refraction.FocusShatter", RefractionPalette.CrystalBright);
            return;
        }

        mp.FocusCooldown = 45;
        Words.Tell(p, "Ascension.Refraction.FocusNoTarget", Color.Silver);
    }

    private static Vector2 FindFlankGround(Vector2 anchor, float offsetX)
    {
        Vector2 probe = anchor + new Vector2(offsetX, 0f);
        if (Crusade.Ground(probe, out Vector2 floor, 32, 72, 12, 16))
            return floor;
        return probe;
    }

    private const byte PacketSnapshot = 0;
    private const byte PacketAnnihilation = 1;

    internal void SyncNow()
    {
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket packet = Conquest.Packet(Channel);
        packet.Write(PacketSnapshot);
        State.Write(packet);
        packet.Send();
    }

    public override void Read(BinaryReader r)
    {
        byte op = r.ReadByte();
        if (op == PacketSnapshot)
        {
            RefractionSnapshot incoming = RefractionSnapshot.Read(r);
            if (Main.netMode != NetmodeID.MultiplayerClient) return;
            State = incoming;
        }
        else if (op == PacketAnnihilation)
        {
            ushort serial = r.ReadUInt16();
            float ratio = r.ReadSingle();
            float anchorX = r.ReadSingle();
            if (Main.netMode != NetmodeID.MultiplayerClient) return;
            if (State.Active && State.Serial == serial)
                ApplyLocalAnnihilationHit(ratio, anchorX);
        }
    }

    public override void NetSend(BinaryWriter writer)
    {
        base.NetSend(writer);
        State.Write(writer);
    }

    public override void NetReceive(BinaryReader reader)
    {
        base.NetReceive(reader);
        RefractionSnapshot incoming = RefractionSnapshot.Read(reader);
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        State = incoming;
    }

    // =========================================================================
    // Boss & Node Callbacks (Server/SP Authoritative)
    // =========================================================================

    internal void RequestPhaseAdvance(RefractionStage nextStage)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !State.Active || State.Ending) return;
        if ((byte)nextStage <= (byte)State.Stage) return;

        // Clear stray encounter projectiles & old-phase nodes for crisp readability
        ClearEncounterProjectiles(State.Serial);
        ClearEncounterNodes(State.Serial);

        var s = State;
        s.Stage = nextStage;
        s.StageTick = 0;
        s.TransitionTick = TransitionDuration;
        s.BreachTick = 0;
        s.SkyBeamTick = 0;
        s.AstrolabeStagger = 0;
        s.PuzzleInverted = false;
        s.KeystoneAlive = false;
        s.CounterFireTick = 0;

        if (nextStage == RefractionStage.Phase2)
        {
            s.PuzzlePattern = 0;
            s.PuzzleTick = 0;
            ComputeNegativeSpaceLayout(ref s, 0);
            Words.Announce("Ascension.Refraction.Phase2Start", RefractionPalette.NegMint);
        }
        else if (nextStage == RefractionStage.Phase3)
        {
            s.AstrolabeOrbit = 0f;
            s.PrismAnchorA = s.Anchor + new Vector2(-280f, -155f);
            s.PrismAnchorB = s.Anchor + new Vector2(280f, -155f);
            _salvoCooldown = 110;
            _skyBeamCooldown = 180;
            Words.Announce("Ascension.Refraction.Phase3Start", RefractionPalette.CrystalBright);
        }
        else if (nextStage == RefractionStage.Phase4)
        {
            s.AnnihilationMax = FirstAnnihilationTicks;
            s.AnnihilationTicks = FirstAnnihilationTicks;
            s.RelayCharge0 = s.RelayCharge1 = s.RelayCharge2 = 0f;
            s.RelayPos0 = FindFlankGround(s.Anchor, -330f) - Vector2.UnitY * 54f;
            s.RelayPos1 = s.Anchor - Vector2.UnitY * 140f;
            s.RelayPos2 = FindFlankGround(s.Anchor, 330f) - Vector2.UnitY * 54f;
            s.RelayCyclesCleared = 0;
            _disruptorCooldown = 190;
            _salvoCooldown = 130;
            _relayGraceTicks = 0;
            Words.Announce("Ascension.Refraction.Phase4Start", RefractionPalette.GoldBright);
        }

        State = s;
        SyncNow();
    }

    internal void TriggerBreach(Vector2 origin, int durationTicks, float bonusBossFraction = 0f, bool staggerAstrolabe = false)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !State.InCombat) return;

        var s = State;
        s.BreachTick = Math.Max(s.BreachTick, durationTicks);
        s.ReflectOrigin = origin;
        if (staggerAstrolabe)
            s.AstrolabeStagger = Math.Max(s.AstrolabeStagger, 180);
        State = s;

        ClearEncounterProjectiles(State.Serial);

        if (ActiveBoss is { } boss)
        {
            boss.velocity *= 0.2f;
            if (bonusBossFraction > 0f && boss.ModNPC is RefractionAvatar avatar)
                avatar.ApplyRefractionShock(bonusBossFraction);
            boss.netUpdate = true;
        }

        SyncNow();
    }

    internal void NotifyNodeDestroyed(RefractionNodeKind kind, Vector2 pos)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !State.InCombat) return;

        switch (kind)
        {
            case RefractionNodeKind.FoldNode:
                TriggerBreach(pos, 180, 0.022f);
                Words.Announce("Ascension.Refraction.NodeBreach", RefractionPalette.GoldBright);
                break;

            case RefractionNodeKind.Keystone:
                if (State.Stage == RefractionStage.Phase2)
                {
                    var s = State;
                    s.PuzzleInverted = true;
                    s.KeystoneAlive = false;
                    s.PuzzleTick = 0;
                    State = s;
                    TriggerBreach(pos, 210, 0.032f);
                    Words.Announce("Ascension.Refraction.SpaceInverted", RefractionPalette.NegMint);
                }
                break;

            case RefractionNodeKind.Disruptor:
                if (State.Stage == RefractionStage.Phase4 && State.CounterFireTick == 0)
                {
                    // Shattering a Disruptor immediately surges the nearest pylon by +18%
                    int nearest = NearestRelayIndex(pos);
                    var s = State;
                    s.SetRelayCharge(nearest, s.GetRelayCharge(nearest) + 18f);
                    State = s;
                    SyncNow();
                }
                break;
        }
    }

    internal void NotifyBossDefeated()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !State.Active || State.Ending) return;
        _bossDefeated = true;
    }

    // =========================================================================
    // Main Tick Loop (Server Authoritative + Client Presentation Cues)
    // =========================================================================

    public override void PostUpdateEverything()
    {
        base.PostUpdateEverything();
        if (Main.gameMenu || !State.Active) return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            ClientPredictAndCues();
            return;
        }

        // Server / SinglePlayer authoritative update
        if (State.Ending)
        {
            var end = State;
            end.StageTick++;
            end.TotalTick++;
            int limit = end.Stage == RefractionStage.OutroWon ? OutroWonDuration : OutroLostDuration;
            end.Fade = MathHelper.Clamp((limit - end.StageTick) / 80f, 0f, 1f);
            State = end;
            if (Main.netMode == NetmodeID.SinglePlayer)
                RunClientCues();

            if (end.StageTick >= limit)
            {
                ClearEncounterEntities(end.Serial);
                ResetAll();
                SyncNow();
            }
            return;
        }

        if (_bossDefeated)
        {
            Finish(won: true);
            return;
        }

        Player nearest = NearestParticipant(State.Anchor, out int partyCount);
        if (nearest == null)
        {
            var away = State;
            away.AwayTicks++;
            State = away;
            if (away.AwayTicks >= WithdrawalLimit)
            {
                Finish(won: false);
                return;
            }
            if (away.AwayTicks % 20 == 1) SyncNow();
            return;
        }

        bool returned = State.AwayTicks > 0;
        var s = State;
        s.AwayTicks = 0;
        s.StageTick++;
        s.TotalTick++;
        s.Fade = Math.Min(1f, s.TotalTick / 55f);
        if (s.TransitionTick > 0) s.TransitionTick--;
        if (s.BreachTick > 0) s.BreachTick--;
        if (s.AstrolabeStagger > 0) s.AstrolabeStagger--;
        if (s.CounterFireTick > 0) s.CounterFireTick--;

        float rotSpeed = s.Stage switch
        {
            RefractionStage.Phase4 => 0.022f,
            RefractionStage.Phase3 => 0.015f,
            _ => 0.008f
        };
        if (s.AstrolabeStagger > 0) rotSpeed *= 0.25f;
        s.AstrolabeAngle += rotSpeed;

        if (s.Stage is RefractionStage.Phase3 or RefractionStage.Phase4)
        {
            float targetOrbit = MathF.Sin(s.TotalTick * 0.0075f) * 0.92f;
            s.AstrolabeOrbit = MathHelper.Lerp(s.AstrolabeOrbit, targetOrbit, 0.04f);
        }

        State = s;

        if (s.TotalTick >= FightSafetyLimit)
        {
            Finish(won: false);
            return;
        }

        switch (State.Stage)
        {
            case RefractionStage.Intro:
                TickIntro(nearest, partyCount);
                break;
            case RefractionStage.Phase1:
                if (!VerifyBossAlive()) return;
                TickPhase1(nearest);
                break;
            case RefractionStage.Phase2:
                if (!VerifyBossAlive()) return;
                TickPhase2(nearest);
                break;
            case RefractionStage.Phase3:
                if (!VerifyBossAlive()) return;
                TickPhase3(nearest);
                break;
            case RefractionStage.Phase4:
                if (!VerifyBossAlive()) return;
                TickPhase4(nearest);
                break;
        }

        if (Main.netMode == NetmodeID.SinglePlayer)
            RunClientCues();

        int syncPeriod = (State.SkyBeamTick is > 0 and <= 125 || State.Stage == RefractionStage.Phase4) ? 5 : 18;
        if (returned || State.StageTick % syncPeriod == 0)
            SyncNow();
    }

    private bool VerifyBossAlive()
    {
        if (ActiveBoss != null) return true;
        if (_bossDefeated) { Finish(won: true); return false; }
        Finish(won: false);
        return false;
    }

    private void TickIntro(Player target, int partyCount)
    {
        if (State.StageTick == IntroBossSpawnTick && State.BossIndex < 0)
        {
            Vector2 spawnPos = State.Anchor - new Vector2(0f, 220f);
            int idx = NPC.NewNPC(new EntitySource_WorldEvent("ascension_refraction"),
                (int)spawnPos.X, (int)spawnPos.Y, ModContent.NPCType<RefractionAvatar>(), Target: target.whoAmI);
            if ((uint)idx >= Main.maxNPCs)
            {
                Finish(won: false);
                return;
            }
            NPC npc = Main.npc[idx];
            if (npc.ModNPC is RefractionAvatar avatar)
                avatar.InitializeEncounter(State.Serial, partyCount);
            npc.netUpdate = true;

            var s = State;
            s.BossIndex = idx;
            State = s;
            SyncNow();
        }

        if (State.StageTick >= IntroDuration)
        {
            var s = State;
            s.Stage = RefractionStage.Phase1;
            s.StageTick = 0;
            State = s;
            _nodeCooldown = 190;
            Words.Announce("Ascension.Refraction.Phase1Start", RefractionPalette.CrystalBright);
            SyncNow();
        }
    }

    private void TickPhase1(Player target)
    {
        if (State.TransitionTick > 0 || State.BreachTick > 0) return;

        if (--_nodeCooldown <= 0)
        {
            _nodeCooldown = 310;
            if (CountNodes(RefractionNodeKind.FoldNode) < 2)
            {
                int side = Main.rand.NextBool() ? 1 : -1;
                Vector2 spot = target.Center + new Vector2(side * Main.rand.NextFloat(175f, 255f), Main.rand.NextFloat(-145f, -55f));
                spot = ClampInsideArena(spot);
                SpawnNode(RefractionNodeKind.FoldNode, spot, target.whoAmI);
            }
        }
    }

    private void TickPhase2(Player target)
    {
        if (State.TransitionTick > 0) return;

        var s = State;
        s.PuzzleTick++;

        if (s.PuzzleInverted)
        {
            // Calm recovery window after inverting the negative space puzzle
            if (s.PuzzleTick >= 240)
            {
                s.PuzzleInverted = false;
                s.PuzzleTick = 0;
                s.PuzzlePattern = (byte)((s.PuzzlePattern + 1) % 4);
                ComputeNegativeSpaceLayout(ref s, s.PuzzlePattern);
                State = s;
                SpawnKeystone(s.KeystonePos, target.whoAmI);
                SyncNow();
            }
            else
            {
                State = s;
            }
            return;
        }

        // Spawn Keystone at start of each negative-space cycle
        if (s.PuzzleTick == 18 && !s.KeystoneAlive)
        {
            s.KeystoneAlive = true;
            State = s;
            SpawnKeystone(s.KeystonePos, target.whoAmI);
            SyncNow();
            return;
        }

        // Positive space lattice sweep fires after 100 ticks of crystal-clear refuge telegraph!
        if (s.PuzzleTick is 110 or 195 or 280 && State.BreachTick == 0 && ActiveBoss is { } boss)
        {
            FireNegativeSpaceSweep(boss, s);
        }

        // Rotate pattern every 360 ticks if not inverted
        if (s.PuzzleTick >= 360)
        {
            ClearEncounterNodes(s.Serial, RefractionNodeKind.Keystone);
            s.KeystoneAlive = false;
            s.PuzzleTick = 0;
            s.PuzzlePattern = (byte)((s.PuzzlePattern + 1) % 4);
            ComputeNegativeSpaceLayout(ref s, s.PuzzlePattern);
            State = s;
            SyncNow();
            return;
        }

        State = s;
    }

    private void ComputeNegativeSpaceLayout(ref RefractionSnapshot s, byte pattern)
    {
        s.SafeRadius = Main.expertMode ? 104f : 118f;
        switch (pattern % 4)
        {
            case 0:
                s.SafeZoneA = s.Anchor + new Vector2(-245f, -72f);
                s.SafeZoneB = s.Anchor + new Vector2(245f, -72f);
                s.KeystonePos = s.SafeZoneA;
                break;
            case 1:
                s.SafeZoneA = s.Anchor + new Vector2(-110f, -185f);
                s.SafeZoneB = s.Anchor + new Vector2(255f, -68f);
                s.KeystonePos = s.SafeZoneB;
                break;
            case 2:
                s.SafeZoneA = s.Anchor + new Vector2(-260f, -150f);
                s.SafeZoneB = s.Anchor + new Vector2(120f, -175f);
                s.KeystonePos = s.SafeZoneB;
                break;
            default:
                s.SafeZoneA = s.Anchor + new Vector2(0f, -84f);
                s.SafeZoneB = s.Anchor + new Vector2(270f, -170f);
                s.KeystonePos = s.SafeZoneA;
                break;
        }
    }

    private void SpawnKeystone(Vector2 pos, int targetPlayer)
    {
        ClearEncounterNodes(State.Serial, RefractionNodeKind.Keystone);
        SpawnNode(RefractionNodeKind.Keystone, pos, targetPlayer);
    }

    private void FireNegativeSpaceSweep(NPC boss, RefractionSnapshot s)
    {
        int dmg = Main.expertMode ? 36 : 30;
        // 6 crystal lattice columns sweeping across positive space; Negative Space zones block damage!
        for (int i = -3; i <= 3; i++)
        {
            float x = s.Anchor.X + i * 165f + ((s.PuzzleTick / 85) % 2 == 0 ? 0f : 72f);
            Vector2 top = new(x, s.Anchor.Y - 460f);
            int p = Projectile.NewProjectile(boss.GetSource_FromAI(), top, new Vector2(0f, 11.5f),
                ModContent.ProjectileType<RefractionNegSweepProj>(), dmg, 1f, Main.myPlayer,
                s.Serial, 0f, 0f);
            if ((uint)p < Main.maxProjectiles)
                Main.projectile[p].netUpdate = true;
        }
    }

    private void TickPhase3(Player target)
    {
        if (State.TransitionTick > 0) return;

        // Maintain two floating Prism Anchors that gently orbit flanks for redirecting the Astrolabe's sky beam
        var s = State;
        float sway = MathF.Sin(s.StageTick * 0.018f) * 32f;
        s.PrismAnchorA = s.Anchor + new Vector2(-285f + sway, -155f + MathF.Cos(s.StageTick * 0.022f) * 26f);
        s.PrismAnchorB = s.Anchor + new Vector2(285f - sway, -155f - MathF.Cos(s.StageTick * 0.022f) * 26f);

        // 1. Periodic Astrolabe Sky Lance Salvos raining from the moving sky god form
        if (s.AstrolabeStagger == 0 && --_salvoCooldown <= 0 && ActiveBoss is { } boss)
        {
            _salvoCooldown = Main.expertMode ? 145 : 175;
            FireAstrolabeLanceSalvo(boss, s, target, Main.expertMode ? 4 : 3);
        }

        // 2. Focused Refraction Beam (evolved Chapter A lesson: guide into Prism Anchor to bend into Boss!)
        if (s.SkyBeamTick == 0)
        {
            if (s.AstrolabeStagger == 0 && s.BreachTick == 0 && --_skyBeamCooldown <= 0)
            {
                Player chosen = PickRoundRobinPlayer(target);
                s.SkyBeamTick = 1;
                s.SkyBeamPlayer = chosen.whoAmI;
                s.SkyBeamTarget = chosen.Center;
                _skyBeamCooldown = 310;
                State = s;
                SyncNow();
                return;
            }
        }
        else
        {
            s.SkyBeamTick++;
            if (s.SkyBeamTick <= 78)
            {
                if ((uint)s.SkyBeamPlayer < Main.maxPlayers && IsNearArena(Main.player[s.SkyBeamPlayer]))
                    s.SkyBeamTarget = Vector2.Lerp(s.SkyBeamTarget, Main.player[s.SkyBeamPlayer].Center, 0.24f);
            }
            else if (s.SkyBeamTick == 121)
            {
                State = s;
                ResolveAstrolabeBeam(s);
                return;
            }
            else if (s.SkyBeamTick >= 152)
            {
                s.SkyBeamTick = 0;
                s.SkyBeamPlayer = -1;
            }
        }

        State = s;
    }

    private void ResolveAstrolabeBeam(RefractionSnapshot s)
    {
        bool hitA = MathF.Abs(s.SkyBeamTarget.X - s.PrismAnchorA.X) <= 74f;
        bool hitB = MathF.Abs(s.SkyBeamTarget.X - s.PrismAnchorB.X) <= 74f;

        if (hitA || hitB)
        {
            Vector2 prismPos = hitA ? s.PrismAnchorA : s.PrismAnchorB;
            TriggerBreach(prismPos, 210, 0.042f, staggerAstrolabe: true);
            Words.Announce("Ascension.Refraction.LanceReflected", RefractionPalette.GoldBright);
            return;
        }

        // Unreflected beam fires a dodgeable vertical sky lance column at the locked coordinate
        if (ActiveBoss is { } boss)
        {
            int dmg = Main.expertMode ? 48 : 38;
            Vector2 skyFrom = RefractionDraw.AstrolabeWorldOrigin(s);
            Vector2 dir = (s.SkyBeamTarget - skyFrom).SafeNormalize(Vector2.UnitY);
            int p = Projectile.NewProjectile(boss.GetSource_FromAI(), s.SkyBeamTarget - dir * 560f, dir * 24f,
                ModContent.ProjectileType<RefractionSkyLanceProj>(), dmg, 2f, Main.myPlayer,
                s.Serial, 1f, 0f);
            if ((uint)p < Main.maxProjectiles)
                Main.projectile[p].netUpdate = true;
        }
        SyncNow();
    }

    private void TickPhase4(Player target)
    {
        if (State.TransitionTick > 0) return;

        var s = State;

        // Periodic lighter Astrolabe rain during Phase IV unless staggered or counter-firing
        if (s.CounterFireTick == 0 && s.AstrolabeStagger == 0 && --_salvoCooldown <= 0 && ActiveBoss is { } boss)
        {
            _salvoCooldown = Main.expertMode ? 165 : 200;
            FireAstrolabeLanceSalvo(boss, s, target, 3);
        }

        // If Counter-Convergence is firing or in grace burn window
        if (s.CounterFireTick > 0)
        {
            State = s;
            return;
        }

        if (_relayGraceTicks > 0)
        {
            _relayGraceTicks--;
            if (_relayGraceTicks == 0)
            {
                // Boss survived the burn window: Astrolabe re-arms a fresh 28s countdown
                s.AnnihilationMax = RepeatAnnihilationTicks;
                s.AnnihilationTicks = RepeatAnnihilationTicks;
                s.RelayCharge0 = s.RelayCharge1 = s.RelayCharge2 = 0f;
                State = s;
                Words.Announce("Ascension.Refraction.CountdownRearmed", RefractionPalette.HazardBright);
                SyncNow();
            }
            return;
        }

        // Spawn Disruptor Shards to threaten Allied Prism Pylons (max 2 active)
        if (--_disruptorCooldown <= 0)
        {
            _disruptorCooldown = Main.expertMode ? 270 : 330;
            if (CountNodes(RefractionNodeKind.Disruptor) < 2)
            {
                int slot = PickUnchargedRelaySlot(s);
                if (slot >= 0)
                {
                    Vector2 spot = s.GetRelayPos(slot) + new Vector2(Main.rand.NextFloat(-48f, 48f), -52f);
                    SpawnNode(RefractionNodeKind.Disruptor, spot, target.whoAmI, slot);
                }
            }
        }

        // Charge Allied Orbital Prism Pylons from nearby active players
        for (int i = 0; i < 3; i++)
        {
            float charge = s.GetRelayCharge(i);
            if (charge >= 100f) continue;

            Vector2 pylon = s.GetRelayPos(i);
            bool jammed = HasDisruptorNear(pylon, 115f);
            int supporters = 0;
            foreach (Player p in Main.ActivePlayers)
            {
                if (!IsNearArena(p)) continue;
                if (p.Center.DistanceSQ(pylon) <= 136f * 136f)
                    supporters++;
            }

            if (supporters > 0)
            {
                // Single player charges a pylon in ~4.6s (jammed: ~11s); multiple players scale politely
                float rate = (jammed ? 0.14f : 0.36f) * (1f + Math.Min(2, supporters - 1) * 0.35f);
                s.SetRelayCharge(i, charge + rate);
            }
        }

        // Check for 3/3 Allied Orbital Prism Relay Counter-Convergence!
        if (s.ChargedRelayCount >= 3)
        {
            ClearEncounterNodes(s.Serial, RefractionNodeKind.Disruptor);
            s.CounterFireTick = 180;
            s.AnnihilationTicks = 0;
            s.RelayCyclesCleared++;
            _relayGraceTicks = 540; // 9s burn + grace before re-arming if boss still alive
            State = s;

            TriggerBreach(s.Anchor - Vector2.UnitY * 180f, 300, 0.085f, staggerAstrolabe: true);
            Words.Announce("Ascension.Refraction.RelayCounterFire", RefractionPalette.GoldBright);
            SyncNow();
            return;
        }

        // Tick real Annihilation Countdown
        s.AnnihilationTicks = Math.Max(0, s.AnnihilationTicks - 1);
        State = s;

        if (s.AnnihilationTicks == 0)
        {
            ExecuteAnnihilationBlast(s);
        }
    }

    private void ExecuteAnnihilationBlast(RefractionSnapshot s)
    {
        Words.Announce("Ascension.Refraction.AnnihilationDetonate", RefractionPalette.HazardBright);

        float ratio = Main.expertMode ? 0.80f : 0.62f;
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            ApplyLocalAnnihilationHit(ratio, s.Anchor.X);
        }
        else if (Main.netMode == NetmodeID.Server)
        {
            ModPacket packet = Conquest.Packet(Channel);
            packet.Write(PacketAnnihilation);
            packet.Write(s.Serial);
            packet.Write(ratio);
            packet.Write(s.Anchor.X);
            packet.Send();
        }

        // Re-arm fresh countdown if any defender survived
        var next = State;
        next.AnnihilationMax = RepeatAnnihilationTicks;
        next.AnnihilationTicks = RepeatAnnihilationTicks;
        next.RelayCharge0 = next.RelayCharge1 = next.RelayCharge2 = 0f;
        State = next;
        SyncNow();
    }

    private void ApplyLocalAnnihilationHit(float ratio, float anchorX)
    {
        if (Main.dedServ) return;
        Player p = Main.LocalPlayer;
        if (!IsNearArena(p)) return;
        int blastDmg = Math.Max(140, (int)(p.statLifeMax2 * ratio));
        int dir = p.Center.X >= anchorX ? 1 : -1;
        BattleEffects.Play("Overload", p.Center, 0.92f, -0.25f);
        BattleEffects.Kick(p.Center, 9f, 1800f);
        BattleEffects.Burst(p.Center, RefractionPalette.HazardBright, 26, 9f);
        p.Hurt(PlayerDeathReason.ByCustomReason(NetworkText.FromKey(Words.Root + "Ascension.Refraction.DeathAnnihilation", p.name)),
            blastDmg, dir, dodgeable: true);
    }

    private void FireAstrolabeLanceSalvo(NPC boss, RefractionSnapshot s, Player target, int count)
    {
        Vector2 origin = RefractionDraw.AstrolabeWorldOrigin(s);
        int dmg = Main.expertMode ? 44 : 35;
        float spread = 240f;
        for (int i = 0; i < count; i++)
        {
            float frac = count == 1 ? 0f : (i / (float)(count - 1)) * 2f - 1f;
            Vector2 dest = new(target.Center.X + frac * spread + Main.rand.NextFloat(-36f, 36f), s.Anchor.Y);
            Vector2 dir = (dest - origin).SafeNormalize(Vector2.UnitY);
            int p = Projectile.NewProjectile(boss.GetSource_FromAI(), origin, dir * 19f,
                ModContent.ProjectileType<RefractionSkyLanceProj>(), dmg, 1.5f, Main.myPlayer,
                s.Serial, 0f, 52f); // ai[2] = 52 ticks telegraph before launch!
            if ((uint)p < Main.maxProjectiles)
                Main.projectile[p].netUpdate = true;
        }
    }

    private void Finish(bool won)
    {
        if (!State.Active || State.Ending) return;

        ClearEncounterEntities(State.Serial);

        won &= !Conquest.Assisted;
        if (won && !_victoryAwarded)
        {
            _victoryAwarded = true;
            Conquest.Win(WinBit, State.Anchor);

            int relicType = ModContent.ItemType<RefractionLens>();
            foreach (Player p in Main.ActivePlayers)
            {
                if (!IsNearArena(p, 480f) || !Conquest.Clean(p)) continue;
                Conquest.Give(p, relicType, 1);
            }

            // Bonus thematic materials at anchor
            var src = new EntitySource_WorldEvent("ascension_refraction_win");
            Item.NewItem(src, (int)State.Anchor.X - 12, (int)State.Anchor.Y - 40, 24, 24,
                ModContent.ItemType<PrismEye>(), Main.rand.Next(3, 6));
            Item.NewItem(src, (int)State.Anchor.X - 12, (int)State.Anchor.Y - 40, 24, 24,
                ModContent.ItemType<WarpEssence>(), Main.rand.Next(6, 11));

            Words.Announce("Ascension.Refraction.Victory", RefractionPalette.GoldBright);
        }
        else if (!won)
        {
            Words.Announce("Ascension.Refraction.Withdrawn", Color.LightSteelBlue);
        }

        var s = State;
        s.Stage = won ? RefractionStage.OutroWon : RefractionStage.OutroLost;
        s.StageTick = 0;
        s.BossIndex = -1;
        s.SkyBeamTick = 0;
        s.BreachTick = 0;
        s.AwayTicks = 0;
        State = s;
        SyncNow();
    }

    // =========================================================================
    // Helper Queries & Scoped Cleanup (Never Touches Unrelated Entities!)
    // =========================================================================

    private Player PickRoundRobinPlayer(Player fallback)
    {
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            _skyBeamPlayerCursor = (_skyBeamPlayerCursor + 1) % Main.maxPlayers;
            Player cand = Main.player[_skyBeamPlayerCursor];
            if (IsNearArena(cand)) return cand;
        }
        return fallback;
    }

    private int NearestRelayIndex(Vector2 pos)
    {
        int best = 0;
        float bestD = float.MaxValue;
        for (int i = 0; i < 3; i++)
        {
            float d = pos.DistanceSQ(State.GetRelayPos(i));
            if (d < bestD) { bestD = d; best = i; }
        }
        return best;
    }

    private static int PickUnchargedRelaySlot(in RefractionSnapshot s)
    {
        int start = Main.rand.Next(3);
        for (int i = 0; i < 3; i++)
        {
            int idx = (start + i) % 3;
            if (s.GetRelayCharge(idx) < 100f) return idx;
        }
        return -1;
    }

    private Vector2 ClampInsideArena(Vector2 pos)
    {
        Vector2 delta = pos - State.Anchor;
        delta.X = Math.Clamp(delta.X, -560f, 560f);
        delta.Y = Math.Clamp(delta.Y, -340f, -44f);
        return State.Anchor + delta;
    }

    private int CountNodes(RefractionNodeKind kind)
    {
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs)
            if (n.ModNPC is RefractionPrismNodeNpc node && node.EncounterSerial == State.Serial && node.Kind == kind)
                count++;
        return count;
    }

    private bool HasDisruptorNear(Vector2 pos, float radius)
    {
        float rSq = radius * radius;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.ModNPC is RefractionPrismNodeNpc node && node.EncounterSerial == State.Serial
                && node.Kind == RefractionNodeKind.Disruptor && n.Center.DistanceSQ(pos) <= rSq)
                return true;
        }
        return false;
    }

    private void SpawnNode(RefractionNodeKind kind, Vector2 pos, int targetPlayer, int relaySlot = 0)
    {
        if (!WorldGen.InWorld((int)(pos.X / 16f), (int)(pos.Y / 16f), 14)) return;
        int id = NPC.NewNPC(new EntitySource_WorldEvent("ascension_refraction_node"),
            (int)pos.X, (int)pos.Y, ModContent.NPCType<RefractionPrismNodeNpc>(), Target: targetPlayer);
        if ((uint)id >= Main.maxNPCs) return;
        NPC npc = Main.npc[id];
        if (npc.ModNPC is RefractionPrismNodeNpc node)
            node.Configure(State.Serial, kind, relaySlot);
        npc.netUpdate = true;
    }

    internal static void ClearEncounterNodes(ushort serial, RefractionNodeKind? onlyKind = null)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || serial == 0) return;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.ModNPC is not RefractionPrismNodeNpc node || node.EncounterSerial != serial) continue;
            if (onlyKind.HasValue && node.Kind != onlyKind.Value) continue;
            n.life = 0;
            n.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: n.whoAmI);
        }
    }

    internal static void ClearEncounterProjectiles(ushort serial)
    {
        if (serial == 0) return;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.ModProjectile is not IRefractionOwnedProj owned || owned.EncounterSerial != serial) continue;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.KillProjectile, number: p.identity, number2: p.owner);
            p.Kill();
        }
    }

    private static void ClearEncounterEntities(ushort serial)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || serial == 0) return;
        foreach (NPC n in Main.ActiveNPCs)
        {
            bool ours = (n.ModNPC is RefractionAvatar av && av.EncounterSerial == serial)
                || (n.ModNPC is RefractionPrismNodeNpc node && node.EncounterSerial == serial);
            if (!ours) continue;
            n.life = 0;
            n.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: n.whoAmI);
        }
        ClearEncounterProjectiles(serial);
    }

    // =========================================================================
    // Client Prediction & Audio/VFX Cues (Strictly Client-Side)
    // =========================================================================

    private void ClientPredictAndCues()
    {
        if (State.AwayTicks == 0 || State.Ending)
        {
            var s = State;
            s.StageTick++;
            s.TotalTick++;
            float rot = s.Stage == RefractionStage.Phase4 ? 0.022f : s.Stage == RefractionStage.Phase3 ? 0.015f : 0.008f;
            if (s.AstrolabeStagger > 0) { rot *= 0.25f; s.AstrolabeStagger--; }
            s.AstrolabeAngle += rot;
            if (s.TransitionTick > 0) s.TransitionTick--;
            if (s.BreachTick > 0) s.BreachTick--;
            if (s.CounterFireTick > 0) s.CounterFireTick--;
            if (s.Stage == RefractionStage.Phase4 && s.CounterFireTick == 0 && s.AnnihilationTicks > 0)
                s.AnnihilationTicks--;
            if (s.Ending)
            {
                int limit = s.Stage == RefractionStage.OutroWon ? OutroWonDuration : OutroLostDuration;
                s.Fade = MathHelper.Clamp((limit - s.StageTick) / 80f, 0f, 1f);
            }
            else
            {
                s.Fade = Math.Min(1f, s.TotalTick / 55f);
            }
            State = s;
        }
        RunClientCues();
    }

    private void RunClientCues()
    {
        if (Main.dedServ || !IsLocalInVisualRange()) return;

        var s = State;
        if (_clientSerial != s.Serial)
        {
            _clientSerial = s.Serial;
            _clientPrevStage = RefractionStage.Idle;
            _clientPrevStageTick = _clientPrevSkyBeamTick = _clientPrevBreach = _clientPrevCounter = _clientPrevAnnih = 0;
        }

        bool stageChanged = _clientPrevStage != s.Stage;
        Vector2 focal = s.Anchor - Vector2.UnitY * 80f;

        if (stageChanged)
        {
            switch (s.Stage)
            {
                case RefractionStage.Intro:
                    BattleEffects.Play("Rift", focal, 0.72f, 0.14f);
                    break;
                case RefractionStage.Phase1:
                    BattleEffects.Play("Split", focal, 0.80f, 0.08f);
                    BattleEffects.Kick(focal, 4.5f, 1400f);
                    break;
                case RefractionStage.Phase2:
                    BattleEffects.Play("Warp", focal, 0.85f, -0.15f);
                    BattleEffects.Kick(focal, 6.5f, 1500f);
                    break;
                case RefractionStage.Phase3:
                    BattleEffects.Play("Toll", focal, 0.90f, -0.22f);
                    BattleEffects.Kick(focal, 8f, 1700f);
                    break;
                case RefractionStage.Phase4:
                    BattleEffects.Play("Alarm", focal, 0.84f, 0.05f);
                    BattleEffects.Play("Boost", focal - Vector2.UnitY * 260f, 0.75f, 0.18f);
                    BattleEffects.Kick(focal, 7f, 1700f);
                    break;
                case RefractionStage.OutroWon:
                    BattleEffects.Play("Honours", focal, 0.82f, 0.04f);
                    BattleEffects.Burst(focal, RefractionPalette.GoldBright, 32, 9f);
                    break;
                case RefractionStage.OutroLost:
                    BattleEffects.Play("Defeat", focal, 0.68f, -0.10f);
                    break;
            }
        }

        if (s.Stage == RefractionStage.Intro && _clientPrevStageTick < IntroBossSpawnTick && s.StageTick >= IntroBossSpawnTick)
        {
            BattleEffects.Play("Blink", focal - Vector2.UnitY * 140f, 0.86f, -0.12f);
            BattleEffects.Burst(focal - Vector2.UnitY * 140f, RefractionPalette.CrystalBright, 24, 7.5f);
            BattleEffects.Kick(focal, 5f, 1400f);
        }

        // Sky beam telegraph & fire cues
        if (s.SkyBeamTick > 0 && _clientPrevSkyBeamTick == 0)
            BattleEffects.Play("Blink", s.SkyBeamTarget, 0.58f, 0.22f);
        if (s.SkyBeamTick >= 79 && _clientPrevSkyBeamTick < 79)
            BattleEffects.Play("Lock", s.SkyBeamTarget, 0.78f, 0.12f);
        if (s.SkyBeamTick >= 121 && _clientPrevSkyBeamTick < 121)
        {
            BattleEffects.Play("Strike", s.SkyBeamTarget, 0.84f, 0.18f);
            BattleEffects.Kick(s.SkyBeamTarget, 5.5f, 1300f);
        }

        // Breach cue
        if (s.BreachTick > 0 && _clientPrevBreach == 0)
        {
            BattleEffects.Play("Shield", s.ReflectOrigin != Vector2.Zero ? s.ReflectOrigin : focal, 0.88f, 0.26f);
            BattleEffects.Burst(s.ReflectOrigin != Vector2.Zero ? s.ReflectOrigin : focal, RefractionPalette.GoldBright, 22, 7.5f);
        }

        // Allied Orbital Relay Counter-Convergence cue
        if (s.CounterFireTick > 0 && _clientPrevCounter == 0)
        {
            BattleEffects.Play("Overload", focal, 0.92f, 0.20f);
            BattleEffects.Kick(focal, 8f, 1750f);
        }

        // Phase IV final 10-second heartbeat pulse
        if (s.Stage == RefractionStage.Phase4 && s.CounterFireTick == 0 && s.AnnihilationTicks is > 0 and <= 600)
        {
            int curSec = (s.AnnihilationTicks + 59) / 60;
            int prevSec = (_clientPrevAnnih + 59) / 60;
            if (curSec < prevSec)
                BattleEffects.Play("Lock", focal, 0.45f, 0.35f - curSec * 0.03f, 2);
        }

        _clientPrevStage = s.Stage;
        _clientPrevStageTick = s.StageTick;
        _clientPrevSkyBeamTick = s.SkyBeamTick;
        _clientPrevBreach = s.BreachTick;
        _clientPrevCounter = s.CounterFireTick;
        _clientPrevAnnih = s.AnnihilationTicks;
    }
}
