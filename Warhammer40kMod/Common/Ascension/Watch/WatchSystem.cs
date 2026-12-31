using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Chapters;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Channel 4 ("Watch") companion arc to Chapter A in the physical Gothic city near Conquest.Site(0).
/// Server-authoritative Expedition system supporting two playable branching routes:
/// - Action 0, Value 0: Street Rescue (Escort Lamp-Warden &amp; 3 residents -> Win bit 0)
/// - Action 0, Value 1: Street Last Stand (Hold West/East barricades with Garrison -> Win bit 1)
/// </summary>
public sealed partial class WatchSystem : Expedition
{
    public static WatchSystem Current => ModContent.GetInstance<WatchSystem>();

    public override int Channel => 4;
    public override bool IsBattle => Active;

    internal const int EntryStormTicks = 540;     // 9s playable entry storm & breach
    internal const int StreetClashLimit = 6000;   // 100s max street clash before escalation/fail
    internal const int BombShockLimit = 3600;     // 60s max bomb shock climax
    internal const int FinalPushLimit = 4800;     // 80s max breach champion resolution
    internal const int EndSceneTicks = 270;       // 4.5s visible aftermath storytelling
    internal const int WithdrawalLimit = 420;     // 7s outside arena before clean withdrawal

    internal static readonly Color WatchAmber = new(246, 192, 88);
    internal static readonly Color WatchViolet = new(198, 134, 255);
    internal static readonly Color WatchCyan = new(102, 224, 255);

    private WatchSnapshot _scene;
    internal WatchSnapshot Scene => _scene;
    public bool Active => _scene.Active;

    private int _host = -1;
    private ushort _mark;
    private int _nextSpawnTick;
    private int _waveCounter;
    private int _bombCooldown;
    private int _activeBombNpc = -1;
    private int _championShotTimer;
    private int _guardShotTimer;
    private int _rescueClearDelay;
    private uint _fallenMask;
    private bool _championSlain;
    private readonly Dictionary<string, byte> _claimedKeepsakes = new(StringComparer.Ordinal);
    private readonly int[] _playerActionDelay = new int[Main.maxPlayers];

    internal int BestRescued { get; private set; }
    internal int BestIntercepts { get; private set; }

    internal bool IsOurNpc(NPC n) => Active && n != null && n.active
        && n.TryGetGlobalNPC<WatchGlobalNpc>(out var tag) && tag.WatchMark == _mark && _mark != 0;

    internal bool IsPointSheltered(Vector2 point)
    {
        if (!_scene.Active || !_scene.ShelterActive)
            return false;
        Vector2 domeCenter = _scene.ShelterPos - Vector2.UnitY * 24f;
        return point.DistanceSQ(domeCenter) <= WatchStage.ShelterRadiusSq;
    }

    private static bool Living(Player p) => p is { active: true, dead: false, ghost: false };
    internal bool PlayerInArena(Player p) => Active && Living(p) && p.DistanceSQ(_scene.Anchor) <= WatchStage.ArenaRadiusSq;

    private void ResetEncounter()
    {
        _scene = default;
        _host = -1;
        _nextSpawnTick = 0;
        _waveCounter = 0;
        _bombCooldown = 0;
        _activeBombNpc = -1;
        _championShotTimer = 0;
        _guardShotTimer = 0;
        _rescueClearDelay = 0;
        _fallenMask = 0;
        _championSlain = false;
    }

    public override void ClearWorld()
    {
        ResetEncounter();
        _mark = 0;
        _claimedKeepsakes.Clear();
        Array.Clear(_playerActionDelay);
        BestRescued = 0;
        BestIntercepts = 0;
        if (!Main.dedServ)
            WatchClientSystem.ClearClientEffects();
    }

    public override void OnWorldUnload()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && Active)
            TeardownEntities();
        ClearWorld();
    }

    public override void PreSaveAndQuit()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && Active)
        {
            TeardownEntities();
            ResetEncounter();
        }
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (BestRescued > 0) tag["watchBestRescued"] = BestRescued;
        if (BestIntercepts > 0) tag["watchBestIntercepts"] = BestIntercepts;
        if (_claimedKeepsakes.Count > 0)
        {
            List<TagCompound> claims = new(_claimedKeepsakes.Count);
            foreach (var (name, mask) in _claimedKeepsakes)
                claims.Add(new TagCompound { ["n"] = name, ["m"] = (int)mask });
            tag["watchClaims"] = claims;
        }
    }

    public override void LoadWorldData(TagCompound tag)
    {
        BestRescued = Math.Clamp(tag.GetInt("watchBestRescued"), 0, 3);
        BestIntercepts = Math.Clamp(tag.GetInt("watchBestIntercepts"), 0, 99);
        _claimedKeepsakes.Clear();
        if (tag.ContainsKey("watchClaims"))
        {
            foreach (TagCompound entry in tag.GetList<TagCompound>("watchClaims"))
            {
                string name = entry.GetString("n");
                byte mask = (byte)(entry.GetInt("m") & 3);
                if (!string.IsNullOrEmpty(name) && mask != 0)
                    _claimedKeepsakes[name] = mask;
            }
        }
    }

    // Initial sync & player rejoin via WorldData
    public override void NetSend(BinaryWriter writer)
    {
        _scene.Write(writer);
        writer.Write((byte)Math.Clamp(BestRescued, 0, 3));
        writer.Write((byte)Math.Clamp(BestIntercepts, 0, 255));
    }

    public override void NetReceive(BinaryReader reader)
    {
        _scene = WatchSnapshot.Read(reader);
        BestRescued = reader.ReadByte();
        BestIntercepts = reader.ReadByte();
    }

    // Real-time SERVER -> CLIENT updates on channel 4
    public override void Read(BinaryReader r)
    {
        try
        {
            WatchPacketTag tag = (WatchPacketTag)r.ReadByte();
            switch (tag)
            {
                case WatchPacketTag.Snapshot:
                    _scene = WatchSnapshot.Read(r);
                    break;
                case WatchPacketTag.Tracer:
                    Vector2 from = new(r.ReadSingle(), r.ReadSingle());
                    Vector2 to = new(r.ReadSingle(), r.ReadSingle());
                    byte style = r.ReadByte();
                    if (!Main.dedServ)
                        WatchClientSystem.AddTracer(from, to, style);
                    break;
                case WatchPacketTag.Pulse:
                    WatchPulseKind kind = (WatchPulseKind)r.ReadByte();
                    Vector2 at = new(r.ReadSingle(), r.ReadSingle());
                    if (!Main.dedServ)
                        WatchClientSystem.PlayPulse(kind, at);
                    break;
                case WatchPacketTag.CancelShots:
                    ushort mark = r.ReadUInt16();
                    CancelLocalProjectiles(mark);
                    break;
            }
        }
        catch (EndOfStreamException) { /* Ignore truncated packets safely. */ }
    }

    internal void SyncSnapshot()
    {
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket packet = Conquest.Packet(Channel);
        packet.Write((byte)WatchPacketTag.Snapshot);
        _scene.Write(packet);
        packet.Send();
    }

    internal void BroadcastTracer(Vector2 from, Vector2 to, byte style)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            ModPacket packet = Conquest.Packet(Channel);
            packet.Write((byte)WatchPacketTag.Tracer);
            packet.Write(from.X);
            packet.Write(from.Y);
            packet.Write(to.X);
            packet.Write(to.Y);
            packet.Write(style);
            packet.Send();
        }
        else if (!Main.dedServ)
        {
            WatchClientSystem.AddTracer(from, to, style);
        }
    }

    internal void BroadcastPulse(WatchPulseKind kind, Vector2 at)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            ModPacket packet = Conquest.Packet(Channel);
            packet.Write((byte)WatchPacketTag.Pulse);
            packet.Write((byte)kind);
            packet.Write(at.X);
            packet.Write(at.Y);
            packet.Send();
        }
        else if (!Main.dedServ)
        {
            WatchClientSystem.PlayPulse(kind, at);
        }
    }

    private void SetBeat(WatchBeat beat, bool announce = false, Color? color = null)
    {
        _scene.Beat = beat;
        _scene.BeatAge = 0;
        if (announce && beat != WatchBeat.None)
            Words.Announce("Ascension.Watch.Beat." + beat, color ?? WatchAmber,
                _scene.Rescued, _scene.Intercepts, _scene.ShelteredCount);
    }

    public override void Handle(Player p, int action, int value, Vector2 aim)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || p == null || !p.active)
            return;

        if ((uint)p.whoAmI < Main.maxPlayers)
        {
            if (_playerActionDelay[p.whoAmI] > 0) return;
            _playerActionDelay[p.whoAmI] = 12;
        }

        switch (action)
        {
            case 0:
                TryStartBranch(p, value);
                break;
            case 1:
                TryCancelEncounter(p);
                break;
            case 2:
                TryFieldSignal(p, value, aim);
                break;
            case 3:
                TrySkipEntryStorm(p);
                break;
            case 4:
                ReportChronicleAndClaim(p);
                break;
            default:
                Words.Tell(p, "Ascension.Watch.UnknownAction", Color.Orange);
                break;
        }
    }

    private void TryStartBranch(Player p, int value)
    {
        if (value is not (0 or 1))
        {
            Words.Tell(p, "Ascension.Watch.InvalidBranch", Color.Orange);
            return;
        }
        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Watch.NotClean", Color.Orange);
            return;
        }
        if (Active || Conquest.Busy)
        {
            Words.Tell(p, "Ascension.Watch.Busy", Color.Orange);
            return;
        }

        Vector2 site = Conquest.Site(0);
        if (!WatchStage.IsValidWorldPos(site) || !Conquest.Near(p, 0))
        {
            Words.Tell(p, "Ascension.Watch.NeedCity", Color.Orange);
            return;
        }

        // Stage positions belong to this new cast. Resetting the previous encounter must never clear them.
        var rescueSpots = new Vector2[3];
        if (!WatchStage.BuildStage(site, out Vector2 anchor, out Vector2 vault, out Vector2 leftPost, out Vector2 rightPost, rescueSpots))
        {
            Words.Tell(p, "Ascension.Watch.NeedCity", Color.Orange);
            return;
        }

        ResetEncounter();
        _mark = (ushort)(0x4000 | ((_mark + 1) & 0x3FFF));
        if (_mark == 0x4000) _mark = 0x4001;
        _host = p.whoAmI;

        WatchBranch branch = (WatchBranch)value;
        int party = CountNearbyCleanPlayers(anchor);
        bool chapterACleared = (ChapterWorld.World.Victories & 1) != 0;
        bool alreadyWonThis = Conquest.Won(value);
        bool alreadyWonOther = Conquest.Won(value == 0 ? 1 : 0);

        _scene = new WatchSnapshot
        {
            Mark = _mark,
            Branch = branch,
            Phase = WatchPhase.EntryStorm,
            Outcome = WatchOutcome.None,
            Beat = WatchBeat.StormBreaks,
            Tick = 0,
            Age = 0,
            Away = 0,
            BeatAge = 0,
            Anchor = anchor,
            Vault = vault,
            LeftPost = leftPost,
            RightPost = rightPost,
            ShelterPos = Vector2.Zero,
            BombTarget = Vector2.Zero,
            LeftBarricade = 100,
            RightBarricade = 100,
            Rescued = 0,
            LostResidents = 0,
            Kills = 0,
            Quota = (byte)(branch == WatchBranch.Rescue ? 9 + 2 * Math.Clamp(party - 1, 0, 3) : 14 + 3 * Math.Clamp(party - 1, 0, 3)),
            Intercepts = 0,
            ShelteredCount = 0,
            BombCycle = 0,
            BombTotal = 2,
            BombTimer = 0,
            BombMaxTimer = 0,
            ShelterTimer = 0,
            SignalCooldown = 0,
            ChampionIndex = -1,
            ChapterAKnown = chapterACleared,
            ReplayRun = alreadyWonThis,
            TwinReady = alreadyWonOther,
            Fade = 0.04f
        };

        SpawnBranchCast(branch, anchor, vault, leftPost, rightPost, rescueSpots);

        string startKey = branch == WatchBranch.Rescue ? "Ascension.Watch.StartRescue" : "Ascension.Watch.StartLastStand";
        Words.Announce(startKey, branch == WatchBranch.Rescue ? WatchAmber : WatchViolet);

        if (chapterACleared)
            Words.Announce("Ascension.Watch.CallbackChapterA", WatchCyan);
        else if (Crusade.World.HasWon(Front.Rift))
            Words.Announce("Ascension.Watch.CallbackRift", WatchViolet);

        if (Conquest.Suited(p))
            Words.Tell(p, "Ascension.Watch.CallbackSuited", WatchAmber);
        if (alreadyWonThis)
            Words.Tell(p, "Ascension.Watch.ReplaySkipHint", Color.Silver);

        BroadcastPulse(WatchPulseKind.BreachStrike, anchor - Vector2.UnitY * 96f);
        SyncSnapshot();
    }

    private void TryCancelEncounter(Player p)
    {
        if (!Active)
        {
            Words.Tell(p, "Ascension.Watch.NotActive", Color.Silver);
            return;
        }
        if (p.whoAmI != _host && p.DistanceSQ(_scene.Anchor) > WatchStage.ArenaRadiusSq)
        {
            Words.Tell(p, "Ascension.Watch.TooFar", Color.Orange);
            return;
        }

        TeardownEntities();
        ResetEncounter();
        Words.Announce("Ascension.Watch.Canceled", Color.LightGray);
        SyncSnapshot();
    }

    private void TrySkipEntryStorm(Player p)
    {
        if (!Active || _scene.Phase != WatchPhase.EntryStorm)
        {
            Words.Tell(p, "Ascension.Watch.CannotSkip", Color.Silver);
            return;
        }
        if (!_scene.ReplayRun)
        {
            Words.Tell(p, "Ascension.Watch.SkipReplayOnly", Color.Orange);
            return;
        }
        if (p.whoAmI != _host && !PlayerInArena(p))
        {
            Words.Tell(p, "Ascension.Watch.TooFar", Color.Orange);
            return;
        }

        EnterPhase(WatchPhase.StreetClash);
    }

    private void TryFieldSignal(Player p, int value, Vector2 aim)
    {
        if (!Active || _scene.Ending)
        {
            Words.Tell(p, "Ascension.Watch.NotActive", Color.Silver);
            return;
        }
        if (!PlayerInArena(p))
        {
            Words.Tell(p, "Ascension.Watch.TooFar", Color.Orange);
            return;
        }
        if (_scene.SignalCooldown > 0)
        {
            Words.Tell(p, "Ascension.Watch.SignalCooling", Color.Orange, (_scene.SignalCooldown + 59) / 60);
            return;
        }

        bool wantWard = value == 1 || (value == 0 && _scene.BombActive);
        bool wantAction = value != 1;
        bool triggered = false;

        if (wantWard)
        {
            Vector2 wardSpot = ResolveShelterAnchor(p);
            _scene.ShelterPos = wardSpot;
            _scene.ShelterTimer = Math.Max(_scene.ShelterTimer, (short)280);
            GrantArenaResolve(wardSpot, 260f, 300);
            BroadcastPulse(WatchPulseKind.RallySignal, wardSpot);
            Words.Tell(p, _scene.Branch == WatchBranch.Rescue ? "Ascension.Watch.WardLanternUp" : "Ascension.Watch.WardAegisUp", WatchAmber);
            triggered = true;
        }

        if (wantAction)
        {
            if (_scene.Branch == WatchBranch.Rescue)
            {
                int rallied = RallyResidentsNear(p, 460f);
                DrawEnemyAggro(p, 520f);
                GrantArenaResolve(p.Center, 220f, 240);
                BroadcastPulse(WatchPulseKind.RallySignal, p.Center);
                if (rallied > 0)
                {
                    SetBeat(WatchBeat.ResidentRallied, announce: false);
                    Words.Tell(p, "Ascension.Watch.RalliedCount", WatchAmber, rallied);
                }
                else
                {
                    Words.Tell(p, "Ascension.Watch.AggroDrawn", WatchCyan);
                }
                triggered = true;
            }
            else
            {
                bool repaired = ReinforceNearestBarricade(p, 18);
                FireSynchronizedGarrisonVolley(p);
                GrantArenaResolve(p.Center, 260f, 240);
                BroadcastPulse(WatchPulseKind.RallySignal, p.Center);
                if (repaired)
                {
                    SetBeat(WatchBeat.BarricadeReinforced, announce: false);
                    Words.Tell(p, "Ascension.Watch.BarricadeBoosted", WatchAmber);
                }
                else
                {
                    Words.Tell(p, "Ascension.Watch.VolleyOrdered", WatchCyan);
                }
                triggered = true;
            }
        }

        if (triggered)
        {
            _scene.SignalCooldown = wantWard && value == 1 ? (short)360 : (short)270;
            SyncSnapshot();
        }
    }

    private void ReportChronicleAndClaim(Player p)
    {
        if (p.dead || p.ghost) return;
        bool won0 = Conquest.Won(0);
        bool won1 = Conquest.Won(1);
        bool chA = (ChapterWorld.World.Victories & 1) != 0;
        int guardRank = Conquest.Rank(p, 24);

        string key = (won0, won1) switch
        {
            (true, true) => "Ascension.Watch.ChronicleBoth",
            (true, false) => "Ascension.Watch.ChronicleRescueOnly",
            (false, true) => "Ascension.Watch.ChronicleHoldOnly",
            _ => "Ascension.Watch.ChronicleNone"
        };
        Words.Tell(p, key, WatchAmber, BestRescued, BestIntercepts, guardRank);

        if (chA)
            Words.Tell(p, "Ascension.Watch.ChronicleChapterADone", WatchCyan);
        else
            Words.Tell(p, "Ascension.Watch.ChronicleChapterAPending", WatchViolet);

        // Safely grant any earned keepsake not yet claimed by this character in this world.
        if (Conquest.Clean(p))
            GrantEarnedKeepsakes(p, won0, won1, silentIfNone: true);
    }

    private void GrantEarnedKeepsakes(Player p, bool allowRescue, bool allowHold, bool silentIfNone)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Conquest.Clean(p)) return;
        _claimedKeepsakes.TryGetValue(p.name, out byte mask);
        bool granted = false;

        if (allowRescue && (mask & 1) == 0)
        {
            Conquest.Give(p, ModContent.ItemType<WatchLanternCharm>(), 1);
            mask |= 1;
            granted = true;
            Words.Tell(p, "Ascension.Watch.GrantedLantern", WatchAmber);
        }
        if (allowHold && (mask & 2) == 0)
        {
            Conquest.Give(p, ModContent.ItemType<WatchBastionSignet>(), 1);
            mask |= 2;
            granted = true;
            Words.Tell(p, "Ascension.Watch.GrantedSignet", WatchAmber);
        }

        if (granted)
        {
            _claimedKeepsakes[p.name] = mask;
            Conquest.SyncWorld();
        }
        else if (!silentIfNone)
        {
            Words.Tell(p, "Ascension.Watch.KeepsakeAlreadyOwned", Color.Silver);
        }
    }

    private void AwardVictoryRewards(WatchOutcome outcome)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;

        int bit = (int)_scene.Branch;
        Conquest.Win(bit, _scene.Anchor);

        if (_scene.Branch == WatchBranch.Rescue && _scene.Rescued > BestRescued)
            BestRescued = _scene.Rescued;
        if (_scene.Intercepts > BestIntercepts)
            BestIntercepts = _scene.Intercepts;

        bool perfect = outcome is WatchOutcome.PerfectRescue or WatchOutcome.UnbrokenLine;
        int ceramiteType = ModContent.ItemType<CeramiteBar>();
        int essenceType = ModContent.ItemType<WarpEssence>();
        int sealType = ModContent.ItemType<RiftSeal>();
        int hornType = ModContent.ItemType<WatchSignalHorn>();

        foreach (Player p in Main.ActivePlayers)
        {
            if (!Conquest.Clean(p) || p.DistanceSQ(_scene.Anchor) > (WatchStage.ArenaRadius + 400f) * (WatchStage.ArenaRadius + 400f))
                continue;

            Conquest.Give(p, ceramiteType, perfect ? 5 : 3);
            if (_scene.Branch == WatchBranch.Rescue)
                Conquest.Give(p, essenceType, perfect ? 4 : 2);
            else
                Conquest.Give(p, sealType, perfect ? 3 : 2);

            if (_scene.Intercepts >= 2 || perfect)
            {
                Conquest.Give(p, essenceType, 2);
                if (!p.HasItem(hornType))
                    Conquest.Give(p, hornType, 1);
            }

            GrantEarnedKeepsakes(p, _scene.Branch == WatchBranch.Rescue, _scene.Branch == WatchBranch.LastStand, silentIfNone: true);
        }

        bool bothWon = Conquest.Won(0) && Conquest.Won(1);
        if (bothWon)
        {
            bool chA = (ChapterWorld.World.Victories & 1) != 0;
            Words.Announce(chA ? "Ascension.Watch.TwinCompleteWithA" : "Ascension.Watch.TwinCompleteBeforeA", Color.Gold);
        }
        else
        {
            Words.Announce(_scene.Branch == WatchBranch.Rescue ? "Ascension.Watch.InviteHoldReplay" : "Ascension.Watch.InviteRescueReplay", WatchCyan);
        }

        Conquest.SyncWorld();
    }

    public override string Status(Player p, int value)
    {
        if (Active)
        {
            if (_scene.BombActive)
            {
                int sec = Math.Max(1, (_scene.BombTimer + 59) / 60);
                return Words.Text("Ascension.Watch.StatusBombAlert", sec, _scene.Intercepts, _scene.ShelteredCount);
            }
            return _scene.Phase switch
            {
                WatchPhase.EntryStorm => Words.Text(_scene.Branch == WatchBranch.Rescue
                    ? "Ascension.Watch.StatusEntryRescue" : "Ascension.Watch.StatusEntryHold"),
                WatchPhase.StreetClash when _scene.Branch == WatchBranch.Rescue =>
                    Words.Text("Ascension.Watch.StatusRescueProgress", _scene.Rescued, 3, _scene.Kills, _scene.Quota)
                    + BuildRescueCompassCue(p),
                WatchPhase.StreetClash =>
                    Words.Text("Ascension.Watch.StatusHoldProgress", _scene.Kills, _scene.Quota, _scene.LeftBarricade, _scene.RightBarricade),
                WatchPhase.BombShock =>
                    Words.Text("Ascension.Watch.StatusShockCycle", _scene.BombCycle, _scene.BombTotal, _scene.Intercepts, _scene.ShelteredCount),
                WatchPhase.FinalPush =>
                    Words.Text("Ascension.Watch.StatusChampion", _scene.Intercepts, _scene.ShelteredCount)
                    + BuildChampionCompassCue(p),
                WatchPhase.Won => Words.Text("Ascension.Watch.StatusWon"),
                WatchPhase.Lost => Words.Text("Ascension.Watch.StatusLost"),
                _ => Words.Text("Ascension.Watch.StatusIdleBoth")
            };
        }

        Vector2 site = Conquest.Site(0);
        if (p == null || !WatchStage.IsValidWorldPos(site) || !Conquest.Near(p, 0))
            return Words.Text("Ascension.Watch.StatusGoCity");

        bool won0 = Conquest.Won(0);
        bool won1 = Conquest.Won(1);
        if (value == 0)
            return Words.Text(won0 ? "Ascension.Watch.StatusBranch0Replay" : "Ascension.Watch.StatusBranch0Ready");
        if (value == 1)
            return Words.Text(won1 ? "Ascension.Watch.StatusBranch1Replay" : "Ascension.Watch.StatusBranch1Ready");

        return (won0, won1) switch
        {
            (true, true) => Words.Text("Ascension.Watch.StatusIdleTwinDone"),
            (true, false) => Words.Text("Ascension.Watch.StatusIdleTryHold"),
            (false, true) => Words.Text("Ascension.Watch.StatusIdleTryRescue"),
            _ => Words.Text("Ascension.Watch.StatusIdleBoth")
        };
    }

    private string BuildRescueCompassCue(Player p)
    {
        if (p == null || !p.active) return string.Empty;

        Vector2 origin = p.Bottom;
        int downedIdx = -1;
        float downedSq = float.MaxValue;
        int pinnedIdx = -1;
        float pinnedSq = float.MaxValue;
        int followIdx = -1;
        float followSq = float.MaxValue;

        for (int i = 1; i <= 3; i++)
        {
            WatchActor a = _scene.GetActor(i);
            if (!a.Alive || a.State == WatchActorState.Sheltered) continue;
            float dSq = a.Position.DistanceSQ(origin);
            if (a.State == WatchActorState.Downed && dSq < downedSq)
            {
                downedSq = dSq;
                downedIdx = i;
            }
            else if (a.State == WatchActorState.Pinned && dSq < pinnedSq)
            {
                pinnedSq = dSq;
                pinnedIdx = i;
            }
            else if (a.State == WatchActorState.Following && dSq < followSq)
            {
                followSq = dSq;
                followIdx = i;
            }
        }

        if (downedIdx >= 0)
            return FormatCompassCue(origin, _scene.GetActor(downedIdx).Position, urgent: true);
        if (pinnedIdx >= 0)
            return FormatCompassCue(origin, _scene.GetActor(pinnedIdx).Position, urgent: false);
        if (followIdx >= 0 && followSq > 180f * 180f)
            return FormatCompassCue(origin, _scene.GetActor(followIdx).Position, urgent: false);
        return string.Empty;
    }

    private string BuildChampionCompassCue(Player p)
    {
        if (p == null || !p.active) return string.Empty;
        NPC champ = GetChampionNpc();
        if (champ == null || champ.Center.DistanceSQ(p.Center) <= 360f * 360f)
            return string.Empty;

        Vector2 d = champ.Center - p.Center;
        string h = MathF.Abs(d.X) >= 96f ? (d.X > 0f ? ">" : "<") : "";
        string v = MathF.Abs(d.Y) >= 96f ? (d.Y > 0f ? "v" : "^") : "";
        return (h.Length > 0 || v.Length > 0) ? $" [{h}{v}]" : string.Empty;
    }

    private static string FormatCompassCue(Vector2 from, Vector2 to, bool urgent)
    {
        Vector2 d = to - from;
        int tx = (int)MathF.Round(MathF.Abs(d.X) / 16f);
        int ty = (int)MathF.Round(MathF.Abs(d.Y) / 16f);
        string prefix = urgent ? "! " : "";
        string h = tx >= 3 ? $"{(d.X >= 0f ? ">" : "<")}{tx}" : "";
        string v = ty >= 3 ? $"{(d.Y >= 0f ? "v" : "^")}{ty}" : "";
        if (h.Length == 0 && v.Length == 0)
            return urgent ? " [!]" : string.Empty;
        if (h.Length > 0 && v.Length > 0)
            return $" [{prefix}{h} {v}]";
        return $" [{prefix}{h}{v}]";
    }

    internal void TeardownEntities()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || _mark == 0) return;

        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!n.TryGetGlobalNPC<WatchGlobalNpc>(out var tag) || tag.WatchMark != _mark) continue;
            tag.Cleaning = true;
            n.life = 0;
            n.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: n.whoAmI);
        }

        CancelLocalProjectiles(_mark);
        if (Main.netMode == NetmodeID.Server)
        {
            ModPacket packet = Conquest.Packet(Channel);
            packet.Write((byte)WatchPacketTag.CancelShots);
            packet.Write(_mark);
            packet.Send();
        }
        _activeBombNpc = -1;
    }

    internal static void CancelLocalProjectiles(ushort mark)
    {
        if (mark == 0) return;
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (!proj.TryGetGlobalProjectile<WatchGlobalProjectile>(out var tag) || tag.WatchMark != mark) continue;
            tag.Canceled = true;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.KillProjectile, number: proj.identity, number2: proj.owner);
            proj.Kill();
        }
    }

    private int CountNearbyCleanPlayers(Vector2 center)
    {
        int count = 0;
        foreach (Player p in Main.ActivePlayers)
            if (Living(p) && p.DistanceSQ(center) <= WatchStage.ArenaRadiusSq)
                count++;
        return Math.Max(1, count);
    }
}
