using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.NPCs.Chaos;
using Warhammer40kMod.Content.NPCs.Legions;
using Warhammer40kMod.Content.NPCs.Necrons;
using Warhammer40kMod.Content.NPCs.Tyranids;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Channel 10 Expedition: Individually opt-in vanilla-world-linked Portents.
///   0 (Win bit 12): Blood Moon Contamination
///   1 (Win bit 13): Dungeon Spatial Ruins
///   2 (Win bit 14): Jungle Hive Infection
///   3 (Win bit 15): Vanilla Boss Victory Escalating Wars
/// </summary>
public sealed class PortentsSystem : Expedition
{
    public override int Channel => 10;
    public override bool IsBattle => ActiveKind >= 0 && Phase == PortentsPhase.Active;

    // Persistent world state
    public byte ArmedMask { get; private set; }
    public byte EscalationLevel { get; private set; }
    public int EscalationClears { get; private set; }
    public byte BossWarCharges { get; private set; }
    public int LastBossNpcType { get; private set; }
    public byte ClearedMask { get; private set; }

    // Synchronized active encounter / omen state
    public sbyte ActiveKind { get; private set; } = -1;
    public PortentsPhase Phase { get; private set; }
    public ushort EncounterSerial { get; private set; }
    public Vector2 Anchor { get; private set; }
    public int Timer { get; private set; }
    public int OmenDuration { get; private set; }
    public int Cooldown { get; private set; }
    public int AwayTicks { get; private set; }
    public int Pressure { get; private set; }
    public int Wave { get; private set; }
    public int MaxWaves { get; private set; }
    public int WaveKills { get; private set; }
    public int WaveQuota { get; private set; }
    public int ExposeTicks { get; private set; }
    public int AnomalyIndex { get; private set; } = -1;
    public byte ActiveTier { get; private set; }
    public byte PartyScale { get; private set; }

    // Server-side transient bookkeeping
    private int _omenHost = -1;
    private int _nextSpawnTick;
    private int _nodeRespawnTick;
    private int _pressureTick;
    private int _syncTick;
    private bool _phase2Triggered;
    private readonly int[,] _dwellTicks = new int[Main.maxPlayers, 3];
    private readonly int[] _surfaceWaitTicks = new int[Main.maxPlayers];

    public bool IsArmed(PortentsKind kind) => (ArmedMask & (1 << (int)kind)) != 0;

    public bool IsWon(PortentsKind kind) =>
        Conquest.Won(PortentsRules.WinBit(kind)) || (ClearedMask & (1 << (int)kind)) != 0;

    public NPC ActiveAnomaly
    {
        get
        {
            if (ActiveKind < 0 || Phase != PortentsPhase.Active || (uint)AnomalyIndex >= Main.maxNPCs)
                return null;
            NPC n = Main.npc[AnomalyIndex];
            if (!n.active || n.type != ModContent.NPCType<PortentsAnomalyNpc>())
                return null;
            return n.GetGlobalNPC<PortentsNpcTag>().Serial == EncounterSerial ? n : null;
        }
    }

    public int LiveNodeCount()
    {
        if (EncounterSerial == 0) return 0;
        int type = ModContent.NPCType<PortentsNodeNpc>();
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type == type && n.GetGlobalNPC<PortentsNpcTag>().Serial == EncounterSerial)
                count++;
        }
        return count;
    }

    public int LiveRaiderCount()
    {
        if (EncounterSerial == 0) return 0;
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs)
        {
            var tag = n.GetGlobalNPC<PortentsNpcTag>();
            if (tag.Serial == EncounterSerial && tag.Role == 0)
                count++;
        }
        return count;
    }

    public bool IsAnomalyShielded()
    {
        if (!IsBattle) return false;
        if (ExposeTicks > 0) return false;
        if ((PortentsKind)ActiveKind == PortentsKind.BossEscalation)
            return WaveKills < WaveQuota || LiveNodeCount() > 0;
        return LiveNodeCount() > 0;
    }

    // =========================================================================
    // World Lifecycle, Save/Load, and Network Synchronization
    // =========================================================================

    private void ResetRuntimeState()
    {
        ActiveKind = -1;
        Phase = PortentsPhase.Idle;
        Anchor = Vector2.Zero;
        Timer = 0;
        OmenDuration = 0;
        AwayTicks = 0;
        Pressure = 0;
        Wave = 0;
        MaxWaves = 0;
        WaveKills = 0;
        WaveQuota = 0;
        ExposeTicks = 0;
        AnomalyIndex = -1;
        ActiveTier = 0;
        PartyScale = 1;
        _omenHost = -1;
        _nextSpawnTick = 0;
        _nodeRespawnTick = 0;
        _pressureTick = 0;
        _syncTick = 0;
        _phase2Triggered = false;
        Array.Clear(_dwellTicks);
        Array.Clear(_surfaceWaitTicks);
    }

    public override void ClearWorld()
    {
        base.ClearWorld();
        ArmedMask = 0;
        EscalationLevel = 0;
        EscalationClears = 0;
        BossWarCharges = 0;
        LastBossNpcType = 0;
        ClearedMask = 0;
        EncounterSerial = 0;
        Cooldown = 0;
        ResetRuntimeState();
    }

    public override void OnWorldUnload()
    {
        base.OnWorldUnload();
        ClearWorld();
    }

    public override void SaveWorldData(TagCompound tag)
    {
        base.SaveWorldData(tag);
        if (ArmedMask != 0) tag["portentsArmed"] = (int)ArmedMask;
        if (EscalationLevel != 0) tag["portentsEscLvl"] = (int)EscalationLevel;
        if (EscalationClears != 0) tag["portentsEscClears"] = EscalationClears;
        if (BossWarCharges != 0) tag["portentsBossCharges"] = (int)BossWarCharges;
        if (LastBossNpcType != 0) tag["portentsLastBoss"] = LastBossNpcType;
        if (ClearedMask != 0) tag["portentsCleared"] = (int)ClearedMask;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        base.LoadWorldData(tag);
        ClearWorld();
        ArmedMask = (byte)(tag.GetInt("portentsArmed") & 0x0F);
        EscalationLevel = (byte)Math.Clamp(tag.GetInt("portentsEscLvl"), 0, 4);
        EscalationClears = Math.Max(0, tag.GetInt("portentsEscClears"));
        BossWarCharges = (byte)Math.Clamp(tag.GetInt("portentsBossCharges"), 0, 3);
        LastBossNpcType = Math.Max(0, tag.GetInt("portentsLastBoss"));
        ClearedMask = (byte)(tag.GetInt("portentsCleared") & 0x0F);
    }

    public override void NetSend(BinaryWriter writer)
    {
        base.NetSend(writer);
        WriteFullState(writer);
    }

    public override void NetReceive(BinaryReader reader)
    {
        base.NetReceive(reader);
        ReadFullState(reader);
    }

    private void WriteFullState(BinaryWriter w)
    {
        w.Write(ArmedMask);
        w.Write(EscalationLevel);
        w.Write(EscalationClears);
        w.Write(BossWarCharges);
        w.Write(LastBossNpcType);
        w.Write(ClearedMask);

        w.Write(ActiveKind);
        w.Write((byte)Phase);
        w.Write(EncounterSerial);
        w.Write(Anchor.X);
        w.Write(Anchor.Y);
        w.Write(Timer);
        w.Write(OmenDuration);
        w.Write(Cooldown);
        w.Write(AwayTicks);
        w.Write((byte)Math.Clamp(Pressure, 0, 100));
        w.Write((byte)Math.Clamp(Wave, 0, 255));
        w.Write((byte)Math.Clamp(MaxWaves, 0, 255));
        w.Write((byte)Math.Clamp(WaveKills, 0, 255));
        w.Write((byte)Math.Clamp(WaveQuota, 0, 255));
        w.Write(ExposeTicks);
        w.Write((short)AnomalyIndex);
        w.Write(ActiveTier);
        w.Write(PartyScale);
    }

    private void ReadFullState(BinaryReader r)
    {
        ArmedMask = (byte)(r.ReadByte() & 0x0F);
        EscalationLevel = (byte)Math.Clamp((int)r.ReadByte(), 0, 4);
        EscalationClears = Math.Max(0, r.ReadInt32());
        BossWarCharges = (byte)Math.Clamp((int)r.ReadByte(), 0, 3);
        LastBossNpcType = Math.Max(0, r.ReadInt32());
        ClearedMask = (byte)(r.ReadByte() & 0x0F);

        ActiveKind = r.ReadSByte();
        Phase = (PortentsPhase)r.ReadByte();
        EncounterSerial = r.ReadUInt16();
        Anchor = new Vector2(r.ReadSingle(), r.ReadSingle());
        Timer = r.ReadInt32();
        OmenDuration = r.ReadInt32();
        Cooldown = r.ReadInt32();
        AwayTicks = r.ReadInt32();
        Pressure = r.ReadByte();
        Wave = r.ReadByte();
        MaxWaves = r.ReadByte();
        WaveKills = r.ReadByte();
        WaveQuota = r.ReadByte();
        ExposeTicks = r.ReadInt32();
        AnomalyIndex = r.ReadInt16();
        ActiveTier = r.ReadByte();
        PartyScale = r.ReadByte();
    }

    internal void BroadcastState()
    {
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket pkt = Conquest.Packet(Channel);
        pkt.Write((byte)PortentsPacketOp.FullState);
        WriteFullState(pkt);
        pkt.Send();
    }

    private void BroadcastClearHazards(ushort serial)
    {
        if (Main.netMode != NetmodeID.Server || serial == 0) return;
        ModPacket pkt = Conquest.Packet(Channel);
        pkt.Write((byte)PortentsPacketOp.ClearHazards);
        pkt.Write(serial);
        pkt.Send();
    }

    internal void EmitCue(PortentsCueKind cue, Vector2 at)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            ModPacket pkt = Conquest.Packet(Channel);
            pkt.Write((byte)PortentsPacketOp.Cue);
            pkt.Write((byte)cue);
            pkt.Write(at.X);
            pkt.Write(at.Y);
            pkt.Send();
            return;
        }
        PlayLocalCue(cue, at);
    }

    public override void Read(BinaryReader reader)
    {
        try
        {
            var op = (PortentsPacketOp)reader.ReadByte();
            switch (op)
            {
                case PortentsPacketOp.FullState:
                    ReadFullState(reader);
                    break;
                case PortentsPacketOp.ClearHazards:
                    CancelLocalProjectiles(reader.ReadUInt16());
                    break;
                case PortentsPacketOp.Cue:
                    {
                        var cue = (PortentsCueKind)reader.ReadByte();
                        Vector2 at = new(reader.ReadSingle(), reader.ReadSingle());
                        PlayLocalCue(cue, at);
                        break;
                    }
            }
        }
        catch (EndOfStreamException) { }
    }

    private static void PlayLocalCue(PortentsCueKind cue, Vector2 at)
    {
        if (Main.dedServ || Main.gameMenu) return;
        switch (cue)
        {
            case PortentsCueKind.OmenStart:
                BattleEffects.Play("Toll", at, 0.72f, -0.25f);
                break;
            case PortentsCueKind.BattleStart:
                BattleEffects.Play("Rift", at, 0.85f);
                BattleEffects.Kick(at, 6f, 1500f);
                break;
            case PortentsCueKind.NodeBreak:
                BattleEffects.Play("Shield", at, 0.82f, 0.16f);
                BattleEffects.Kick(at, 4f, 1200f);
                break;
            case PortentsCueKind.WaveAdvance:
                BattleEffects.Play("Wave", at, 0.82f);
                break;
            case PortentsCueKind.Victory:
                BattleEffects.Play("Honours", at, 0.85f);
                BattleEffects.Kick(at, 6f, 1600f);
                break;
            case PortentsCueKind.Retreat:
                BattleEffects.Play("Defeat", at, 0.72f);
                break;
            case PortentsCueKind.HazardWarn:
                BattleEffects.Play("Lock", at, 0.64f);
                break;
            case PortentsCueKind.HazardStrike:
                BattleEffects.Play("Strike", at, 0.74f);
                break;
        }
    }

    // =========================================================================
    // Channel 10 Command & Atlas Integration
    // =========================================================================

    public override void Handle(Player p, int action, int value, Vector2 aim)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || p == null || !p.active)
            return;

        if (!PortentsPermissions.CanToggle(p, out string denialKey))
        {
            Words.Tell(p, denialKey, Color.Orange);
            return;
        }

        switch (action)
        {
            case 0: // Arm / Opt-in (value 0..3)
                if ((uint)value >= PortentsRules.Count)
                {
                    Words.Tell(p, "Ascension.Portents.InvalidValue", Color.Orange);
                    return;
                }
                ArmPortent(p, (PortentsKind)value);
                break;

            case 1: // Opt-out / Disarm (value 0..3, or 4 = all)
                if (value == PortentsRules.Count)
                {
                    DisarmAll(p);
                    return;
                }
                if ((uint)value >= PortentsRules.Count)
                {
                    Words.Tell(p, "Ascension.Portents.InvalidValue", Color.Orange);
                    return;
                }
                DisarmPortent(p, (PortentsKind)value);
                break;

            case 2: // Cancel / Withdraw active encounter or pending Omen (preserves opt-ins)
                CancelActiveEncounter(p, silentIfIdle: false);
                break;

            case 3: // Field Interact / Engage at current time + location + progression
                if ((uint)value >= PortentsRules.Count)
                {
                    Words.Tell(p, "Ascension.Portents.InvalidValue", Color.Orange);
                    return;
                }
                FieldEngageOrPing(p, (PortentsKind)value);
                break;

            case 4: // Toggle opt-in convenience action (value 0..3)
                if ((uint)value >= PortentsRules.Count)
                {
                    Words.Tell(p, "Ascension.Portents.InvalidValue", Color.Orange);
                    return;
                }
                PortentsKind kind = (PortentsKind)value;
                if (IsArmed(kind)) DisarmPortent(p, kind);
                else ArmPortent(p, kind);
                break;

            default:
                Words.Tell(p, "Ascension.Portents.InvalidAction", Color.Orange);
                break;
        }
    }

    private void ArmPortent(Player p, PortentsKind kind)
    {
        byte bit = (byte)(1 << (int)kind);
        string title = Words.Text("Ascension.Portents.Name" + (int)kind);
        Color accent = PortentsPalette.For(kind).Accent;

        if ((ArmedMask & bit) != 0)
        {
            Words.Tell(p, "Ascension.Portents.AlreadyArmed", accent, title, BuildReadinessHint(p, kind));
            return;
        }

        ArmedMask |= bit;
        BroadcastState();
        Conquest.SyncWorld();
        Words.Announce("Ascension.Portents.Armed", accent, title);
        Words.Tell(p, "Ascension.Portents.ArmHint", Color.LightGoldenrodYellow, BuildReadinessHint(p, kind));
    }

    private void DisarmPortent(Player p, PortentsKind kind)
    {
        byte bit = (byte)(1 << (int)kind);
        string title = Words.Text("Ascension.Portents.Name" + (int)kind);

        if ((ArmedMask & bit) == 0)
        {
            Words.Tell(p, "Ascension.Portents.AlreadyDisarmed", Color.Silver, title);
            return;
        }

        ArmedMask &= (byte)~bit;
        if (ActiveKind == (sbyte)kind && Phase is PortentsPhase.Omen or PortentsPhase.Active)
            CancelActiveEncounter(p, silentIfIdle: true);

        BroadcastState();
        Conquest.SyncWorld();
        Words.Announce("Ascension.Portents.Disarmed", Color.LightGray, title);
    }

    private void DisarmAll(Player p)
    {
        bool hadAny = ArmedMask != 0 || Phase is PortentsPhase.Omen or PortentsPhase.Active;
        ArmedMask = 0;
        if (Phase is PortentsPhase.Omen or PortentsPhase.Active)
            CancelActiveEncounter(p, silentIfIdle: true);

        BroadcastState();
        Conquest.SyncWorld();
        if (hadAny) Words.Announce("Ascension.Portents.DisarmedAll", Color.LightGray);
        else Words.Tell(p, "Ascension.Portents.NoneArmed", Color.Silver);
    }

    private void CancelActiveEncounter(Player p, bool silentIfIdle)
    {
        if (Phase is not (PortentsPhase.Omen or PortentsPhase.Active))
        {
            if (!silentIfIdle && p != null)
                Words.Tell(p, "Ascension.Portents.NothingToCancel", Color.Silver);
            return;
        }

        string title = Words.Text("Ascension.Portents.Name" + ActiveKind);
        Vector2 where = Anchor != Vector2.Zero ? Anchor : (p?.Center ?? Vector2.Zero);
        CleanupEncounterEntities(EncounterSerial);
        ResetRuntimeState();
        Cooldown = 15 * 60;
        EmitCue(PortentsCueKind.Retreat, where);
        Words.Announce("Ascension.Portents.Canceled", Color.LightGray, title);
        BroadcastState();
    }

    private void FieldEngageOrPing(Player p, PortentsKind kind)
    {
        string title = Words.Text("Ascension.Portents.Name" + (int)kind);
        Color accent = PortentsPalette.For(kind).Accent;

        if (Phase == PortentsPhase.Active && ActiveKind == (sbyte)kind)
        {
            int distTiles = (int)MathF.Ceiling(p.Distance(Anchor) / 16f);
            string dir = p.Center.X < Anchor.X ? ">" : "<";
            Words.Tell(p, "Ascension.Portents.PingActive", accent, title, dir, distTiles, BuildObjectiveText());
            return;
        }

        if (Phase == PortentsPhase.Omen && ActiveKind == (sbyte)kind)
        {
            if (p.whoAmI == _omenHost && Conquest.Clean(p) && !PortentsRules.WorldBusy
                && PortentsRules.EnvironmentMet(p, kind, out _))
            {
                BeginActiveEncounter(p, kind, Anchor);
                return;
            }
            int sec = Math.Max(1, (Timer + 59) / 60);
            Words.Tell(p, "Ascension.Portents.OmenWaiting", accent, title, sec);
            return;
        }

        if (!IsArmed(kind))
        {
            Words.Tell(p, "Ascension.Portents.NotArmed", Color.Orange, title, (int)kind);
            return;
        }

        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Core.EndDrill", Color.Orange);
            return;
        }

        if (Cooldown > 0)
        {
            Words.Tell(p, "Ascension.Portents.Cooling", Color.Orange, (Cooldown + 59) / 60);
            return;
        }

        if (Phase != PortentsPhase.Idle || PortentsRules.WorldBusy)
        {
            Words.Tell(p, "Ascension.Portents.WorldBusy", Color.Orange);
            return;
        }

        if (!PortentsRules.ProgressionMet(kind, out string progReq))
        {
            Words.Tell(p, progReq, Color.Orange);
            return;
        }

        if (!PortentsRules.EnvironmentMet(p, kind, out string envReq))
        {
            Words.Tell(p, envReq, Color.Orange);
            return;
        }

        if (kind == PortentsKind.BossEscalation && BossWarCharges == 0 && !IsWon(PortentsKind.BossEscalation))
        {
            Words.Tell(p, "Ascension.Portents.NeedBossVictory", Color.Orange);
            return;
        }

        if (!PortentsRules.FindAnchor(p, kind, out Vector2 anchor))
        {
            Words.Tell(p, "Ascension.Portents.InvalidLocation", Color.Orange);
            return;
        }

        BeginActiveEncounter(p, kind, anchor);
    }

    public override string Status(Player p, int value)
    {
        if (!PortentsPermissions.Enabled)
            return Words.Text("Ascension.Portents.StatusDisabled");

        // Overall summary when value >= 4
        if (value >= PortentsRules.Count)
        {
            if (ActiveKind >= 0 && Phase is PortentsPhase.Omen or PortentsPhase.Active)
                return StatusForKind(p, (PortentsKind)ActiveKind);

            int armed = System.Numerics.BitOperations.PopCount(ArmedMask);
            int cleared = 0;
            for (int i = 0; i < PortentsRules.Count; i++)
                if (IsWon((PortentsKind)i)) cleared++;

            return Words.Text("Ascension.Portents.StatusSummary", cleared, armed, BossWarCharges);
        }

        PortentsKind kind = (PortentsKind)Math.Clamp(value, 0, PortentsRules.Count - 1);
        return StatusForKind(p, kind);
    }

    private string StatusForKind(Player p, PortentsKind kind)
    {
        string name = Words.Text("Ascension.Portents.Name" + (int)kind);

        if (ActiveKind == (sbyte)kind && Phase == PortentsPhase.Active)
            return Words.Text("Ascension.Portents.StatusActive", name, BuildObjectiveText(), Pressure);

        if (ActiveKind == (sbyte)kind && Phase == PortentsPhase.Omen)
            return Words.Text("Ascension.Portents.StatusOmen", name, Math.Max(1, (Timer + 59) / 60));

        if (ActiveKind >= 0 && Phase == PortentsPhase.Active && valueMatchesFallback(kind))
        {
            string activeName = Words.Text("Ascension.Portents.Name" + ActiveKind);
            return Words.Text("Ascension.Portents.StatusOtherActive", name, activeName, BuildObjectiveText());
        }

        bool armed = IsArmed(kind);
        bool won = IsWon(kind);

        if (!armed)
            return Words.Text(won ? "Ascension.Portents.StatusClearedOff" : "Ascension.Portents.StatusOff", name);

        string hint = BuildReadinessHint(p, kind);
        return Words.Text(won ? "Ascension.Portents.StatusClearedArmed" : "Ascension.Portents.StatusArmed", name, hint);
    }

    private bool valueMatchesFallback(PortentsKind kind) => kind == PortentsKind.BloodMoon && ActiveKind != 0;

    internal string BuildReadinessHint(Player p, PortentsKind kind)
    {
        if (!PortentsRules.ProgressionMet(kind, out string progReq))
            return Words.Text(progReq);

        if (kind == PortentsKind.BossEscalation && BossWarCharges == 0 && !IsWon(PortentsKind.BossEscalation))
            return Words.Text("Ascension.Portents.NeedBossVictory");

        if (p != null && !PortentsRules.EnvironmentMet(p, kind, out string envReq))
            return Words.Text(envReq);

        if (kind == PortentsKind.BossEscalation && BossWarCharges > 0)
            return Words.Text("Ascension.Portents.ReadyBossCharged", BossWarCharges,
                PortentsRules.EscalationTier(PortentsRules.WorldTier(), EscalationLevel));

        return Words.Text("Ascension.Portents.ReadyHere");
    }

    internal string BuildObjectiveText()
    {
        if (ActiveKind < 0) return "";
        if (Phase == PortentsPhase.Omen)
            return Words.Text("Ascension.Portents.HudOmen", Math.Max(1, (Timer + 59) / 60));

        PortentsKind kind = (PortentsKind)ActiveKind;
        int nodes = LiveNodeCount();

        if (ExposeTicks > 0)
            return Words.Text("Ascension.Portents.HudExposed", Math.Max(1, (ExposeTicks + 59) / 60));

        return kind switch
        {
            PortentsKind.BloodMoon => nodes > 0
                ? Words.Text("Ascension.Portents.HudBloodNodes", nodes)
                : Words.Text("Ascension.Portents.HudBloodCore"),
            PortentsKind.DungeonRuin => nodes > 0
                ? Words.Text("Ascension.Portents.HudRuinNodes", nodes)
                : Words.Text("Ascension.Portents.HudRuinCore"),
            PortentsKind.JungleHive => nodes > 0
                ? Words.Text("Ascension.Portents.HudHiveNodes", nodes)
                : Words.Text("Ascension.Portents.HudHiveCore"),
            _ => WaveKills < WaveQuota
                ? Words.Text("Ascension.Portents.HudWarWave", Wave, MaxWaves, WaveKills, WaveQuota)
                : nodes > 0
                    ? Words.Text("Ascension.Portents.HudWarNodes", nodes)
                    : Words.Text("Ascension.Portents.HudWarCore")
        };
    }

    // =========================================================================
    // Vanilla Boss Victory Hook (Portent 3)
    // =========================================================================

    internal void OnVanillaBossDefeated(NPC boss)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !PortentsPermissions.Enabled)
            return;

        if (!IsArmed(PortentsKind.BossEscalation))
            return;

        // Require at least one clean active player so debug/practice never feeds war escalation.
        Player witness = null;
        float bestDist = float.MaxValue;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!Conquest.Clean(p)) continue;
            float d = p.DistanceSQ(boss.Center);
            if (d < bestDist)
            {
                bestDist = d;
                witness = p;
            }
        }
        if (witness == null) return;

        LastBossNpcType = boss.type;
        if (BossWarCharges < 3) BossWarCharges++;

        int worldTier = PortentsRules.WorldTier();
        byte nextLevel = (byte)PortentsRules.EscalationTier(worldTier, EscalationLevel);
        if (nextLevel > EscalationLevel) EscalationLevel = nextLevel;

        var bossName = Lang.GetNPCName(boss.type).ToNetworkText();
        int displayTier = PortentsRules.EscalationTier(worldTier, EscalationLevel);

        if (PortentsPermissions.AutoTrigger && Phase == PortentsPhase.Idle && Cooldown <= 0
            && !PortentsRules.WorldBusy && witness.ZoneOverworldHeight
            && PortentsRules.FindAnchor(witness, PortentsKind.BossEscalation, out Vector2 anchor))
        {
            Words.Announce("Ascension.Portents.BossEchoSurface", PortentsPalette.BossEscalation.Accent, bossName, displayTier);
            StartOmen(witness, PortentsKind.BossEscalation, anchor, 18 * 60);
        }
        else
        {
            Words.Announce("Ascension.Portents.BossEchoStored", PortentsPalette.BossEscalation.Accent,
                bossName, displayTier, BossWarCharges);
            BroadcastState();
        }
        Conquest.SyncWorld();
    }

    // =========================================================================
    // Omen, Battle Launch, and Active Encounter Loop
    // =========================================================================

    private void StartOmen(Player host, PortentsKind kind, Vector2 anchor, int durationTicks)
    {
        if (Phase != PortentsPhase.Idle || PortentsRules.WorldBusy || !Conquest.Clean(host))
            return;

        if (++EncounterSerial == 0) EncounterSerial = 1;
        ActiveKind = (sbyte)kind;
        Phase = PortentsPhase.Omen;
        Anchor = anchor;
        OmenDuration = durationTicks;
        Timer = durationTicks;
        _omenHost = host.whoAmI;
        ActiveTier = (byte)PortentsRules.WorldTier();
        Pressure = 0;

        // Spawn world-space Omen Sigil projectile (non-damaging, zero Begin/End)
        PortentsAnomalyNpc.SpawnHazard(
            new EntitySource_WorldEvent("TerraFalls.PortentsOmen"),
            Anchor, Vector2.Zero, 5, 0, EncounterSerial);

        string title = Words.Text("Ascension.Portents.Name" + (int)kind);
        Words.Announce("Ascension.Portents.OmenAnnounce", PortentsPalette.For(kind).Accent, title, durationTicks / 60);
        EmitCue(PortentsCueKind.OmenStart, Anchor);
        BroadcastState();
    }

    private void BeginActiveEncounter(Player host, PortentsKind kind, Vector2 anchor)
    {
        if (PortentsRules.WorldBusy || !Conquest.Clean(host))
            return;

        // Clean any prior Omen sigil
        if (EncounterSerial != 0 && Phase == PortentsPhase.Omen)
            CleanupEncounterEntities(EncounterSerial);

        if (++EncounterSerial == 0) EncounterSerial = 1;

        ActiveKind = (sbyte)kind;
        Phase = PortentsPhase.Active;
        Anchor = anchor;
        AwayTicks = 0;
        Pressure = 0;
        ExposeTicks = 0;
        _phase2Triggered = false;
        _nextSpawnTick = 60;
        _nodeRespawnTick = 0;
        _pressureTick = 0;

        int worldTier = PortentsRules.WorldTier();
        int party = CountParticipantsNear(anchor);
        PartyScale = (byte)Math.Clamp(party, 1, 5);

        if (kind == PortentsKind.BossEscalation)
        {
            int escTier = PortentsRules.EscalationTier(worldTier, EscalationLevel);
            ActiveTier = (byte)Math.Clamp(escTier - 1, 0, 3);
            Wave = 1;
            MaxWaves = escTier <= 2 ? 2 : 3;
            WaveKills = 0;
            WaveQuota = 5 + escTier * 2 + (PartyScale - 1) * 2;
            Timer = 5 * 60 * 60;
        }
        else
        {
            ActiveTier = (byte)worldTier;
            Wave = 1;
            MaxWaves = 1;
            WaveKills = 0;
            WaveQuota = 0;
            Timer = (kind == PortentsKind.BloodMoon ? 240 : 270) * 60;
        }

        // Spawn centerpiece Anomaly NPC
        int anomalyType = ModContent.NPCType<PortentsAnomalyNpc>();
        int idx = NPC.NewNPC(
            new EntitySource_WorldEvent("TerraFalls.Portents"),
            (int)anchor.X, (int)anchor.Y, anomalyType,
            ai0: (float)kind, ai1: 0f, ai2: 0f, ai3: 1f);

        if ((uint)idx >= Main.maxNPCs)
        {
            ResetRuntimeState();
            BroadcastState();
            return;
        }

        NPC anomaly = Main.npc[idx];
        int baseHp = kind switch
        {
            PortentsKind.BloodMoon => 1650,
            PortentsKind.DungeonRuin => 1950,
            PortentsKind.JungleHive => 1850,
            _ => 2100
        };
        anomaly.life = anomaly.lifeMax = PortentsRules.ScaleHp(baseHp, ActiveTier, PartyScale);
        anomaly.defense = 10 + ActiveTier * 6;
        anomaly.damage = PortentsRules.ScaleDamage(22, ActiveTier);
        var aTag = anomaly.GetGlobalNPC<PortentsNpcTag>();
        aTag.Serial = EncounterSerial;
        aTag.Role = 1;
        aTag.PortentKind = (byte)kind;
        aTag.SuppressLoot = true;
        anomaly.netUpdate = true;
        AnomalyIndex = idx;

        // Spawn initial sub-objective nodes
        int initialNodes = kind switch
        {
            PortentsKind.BloodMoon => 2,
            PortentsKind.DungeonRuin => 2,
            PortentsKind.JungleHive => 3,
            _ => ActiveTier >= 2 ? 2 : 1
        };
        SpawnNodes(kind, initialNodes);

        string title = Words.Text("Ascension.Portents.Name" + (int)kind);
        Words.Announce("Ascension.Portents.Start" + (int)kind, PortentsPalette.For(kind).Accent, title, ActiveTier + 1);
        EmitCue(PortentsCueKind.BattleStart, anchor);
        BroadcastState();
    }

    private void SpawnNodes(PortentsKind kind, int count)
    {
        if (AnomalyIndex < 0) return;
        int nodeType = ModContent.NPCType<PortentsNodeNpc>();
        int baseNodeHp = kind switch
        {
            PortentsKind.BloodMoon => 280,
            PortentsKind.DungeonRuin => 300,
            PortentsKind.JungleHive => 250,
            _ => 340
        };

        for (int i = 0; i < count; i++)
        {
            Vector2 pos;
            if (kind == PortentsKind.BloodMoon)
            {
                float ang = i * (MathHelper.TwoPi / Math.Max(1, count));
                pos = Anchor + new Vector2(MathF.Cos(ang) * 168f, MathF.Sin(ang) * 84f - 16f);
            }
            else if (!PortentsRules.FindOpenSpotNear(Anchor, 175f, 340f, 38, 38, out pos))
            {
                pos = Anchor + new Vector2((i % 2 == 0 ? 1 : -1) * 180f, -36f);
            }

            int id = NPC.NewNPC(
                new EntitySource_WorldEvent("TerraFalls.PortentsNode"),
                (int)pos.X, (int)pos.Y, nodeType,
                ai0: (float)kind, ai1: 0f, ai2: i, ai3: AnomalyIndex);
            if ((uint)id >= Main.maxNPCs) continue;

            NPC node = Main.npc[id];
            node.life = node.lifeMax = PortentsRules.ScaleHp(baseNodeHp, ActiveTier, PartyScale);
            node.defense = 6 + ActiveTier * 4;
            var tag = node.GetGlobalNPC<PortentsNpcTag>();
            tag.Serial = EncounterSerial;
            tag.Role = 2;
            tag.PortentKind = (byte)kind;
            tag.SuppressLoot = true;
            node.netUpdate = true;
        }
    }

    private void SpawnRaider(PortentsKind kind)
    {
        int type = ChooseRaiderType(kind, ActiveTier);
        bool flyer = type == ModContent.NPCType<Scarab>();
        Vector2 pos;
        if (kind is PortentsKind.BloodMoon or PortentsKind.BossEscalation && !flyer)
        {
            float side = Main.rand.NextBool() ? 1f : -1f;
            Vector2 probe = Anchor + new Vector2(side * Main.rand.NextFloat(300f, 520f), 110f);
            if (!Crusade.Ground(probe, out pos, 44, 66, 14, 24))
                pos = Anchor + new Vector2(side * 280f, -20f);
        }
        else
        {
            if (!PortentsRules.FindOpenSpotNear(Anchor, 220f, 440f, 44, 56, out pos))
                pos = Anchor + new Vector2(Main.rand.NextBool() ? 240f : -240f, -30f);
        }

        int id = NPC.NewNPC(new EntitySource_WorldEvent("TerraFalls.PortentsRaider"), (int)pos.X, (int)pos.Y, type);
        if ((uint)id >= Main.maxNPCs) return;

        NPC n = Main.npc[id];
        if (!flyer && kind is PortentsKind.BloodMoon or PortentsKind.BossEscalation)
            n.Bottom = pos;

        // Scale raider cleanly for Pre-Hardmode vs. higher tiers
        float hpScale = ActiveTier switch { 0 => 0.72f, 1 => 1.05f, 2 => 1.42f, _ => 1.80f };
        n.life = n.lifeMax = Math.Max(65, (int)(n.lifeMax * hpScale));
        n.damage = Math.Max(14, (int)(n.damage * (0.78f + ActiveTier * 0.20f)));

        var tag = n.GetGlobalNPC<PortentsNpcTag>();
        tag.Serial = EncounterSerial;
        tag.Role = 0;
        tag.PortentKind = (byte)kind;
        tag.SuppressLoot = true;
        n.TargetClosest(false);
        n.netUpdate = true;
    }

    private static int ChooseRaiderType(PortentsKind kind, int tier)
    {
        return kind switch
        {
            PortentsKind.BloodMoon => tier switch
            {
                0 => Main.rand.NextBool(3) ? ModContent.NPCType<Nurgling>() : ModContent.NPCType<KhorneBloodletter>(),
                1 => Main.rand.Next(3) switch
                {
                    0 => ModContent.NPCType<ChaosSpaceMarine>(),
                    1 => ModContent.NPCType<Berserker>(),
                    _ => ModContent.NPCType<KhorneBloodletter>()
                },
                _ => Main.rand.NextBool() ? ModContent.NPCType<Berserker>() : ModContent.NPCType<ChaosSpaceMarine>()
            },

            PortentsKind.DungeonRuin => tier switch
            {
                0 => Main.rand.NextBool(3) ? ModContent.NPCType<FlayedOne>() : ModContent.NPCType<Scarab>(),
                1 => Main.rand.Next(3) switch
                {
                    0 => ModContent.NPCType<NecronWarrior>(),
                    1 => ModContent.NPCType<FlayedOne>(),
                    _ => ModContent.NPCType<Scarab>()
                },
                _ => Main.rand.Next(3) switch
                {
                    0 => ModContent.NPCType<RubricMarine>(),
                    1 => ModContent.NPCType<NecronWarrior>(),
                    _ => ModContent.NPCType<FlayedOne>()
                }
            },

            PortentsKind.JungleHive => tier switch
            {
                0 => Main.rand.NextBool() ? ModContent.NPCType<TyranidHormagaunt>() : ModContent.NPCType<Termagant>(),
                1 => Main.rand.Next(3) switch
                {
                    0 => ModContent.NPCType<TyranidWarrior>(),
                    1 => ModContent.NPCType<Termagant>(),
                    _ => ModContent.NPCType<TyranidHormagaunt>()
                },
                _ => Main.rand.Next(3) switch
                {
                    0 => ModContent.NPCType<PlagueMarine>(),
                    1 => ModContent.NPCType<TyranidWarrior>(),
                    _ => ModContent.NPCType<Termagant>()
                }
            },

            _ => tier switch // BossEscalation combined-arms
            {
                0 => Main.rand.Next(4) switch
                {
                    0 => ModContent.NPCType<KhorneBloodletter>(),
                    1 => ModContent.NPCType<TyranidHormagaunt>(),
                    2 => ModContent.NPCType<Scarab>(),
                    _ => ModContent.NPCType<Nurgling>()
                },
                1 => Main.rand.Next(4) switch
                {
                    0 => ModContent.NPCType<ChaosSpaceMarine>(),
                    1 => ModContent.NPCType<NecronWarrior>(),
                    2 => ModContent.NPCType<Termagant>(),
                    _ => ModContent.NPCType<SlaaneshDaemonette>()
                },
                2 => Main.rand.Next(5) switch
                {
                    0 => ModContent.NPCType<Berserker>(),
                    1 => ModContent.NPCType<PlagueMarine>(),
                    2 => ModContent.NPCType<RubricMarine>(),
                    3 => ModContent.NPCType<TyranidWarrior>(),
                    _ => ModContent.NPCType<FlayedOne>()
                },
                _ => Main.rand.Next(5) switch
                {
                    0 => ModContent.NPCType<NoiseMarine>(),
                    1 => ModContent.NPCType<RubricMarine>(),
                    2 => ModContent.NPCType<Berserker>(),
                    3 => ModContent.NPCType<TyranidWarrior>(),
                    _ => ModContent.NPCType<NecronWarrior>()
                }
            }
        };
    }

    internal void OnPortentNpcKilled(NPC npc, PortentsNpcTag tag)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !IsBattle || tag.Serial != EncounterSerial)
            return;

        PortentsKind kind = (PortentsKind)ActiveKind;

        if (tag.Role == 1) // Centerpiece Anomaly destroyed -> VICTORY!
        {
            CompleteEncounter(won: true, reasonKey: null);
            return;
        }

        if (tag.Role == 2) // Sub-objective node shattered -> Tactical counterplay payoff!
        {
            EmitCue(PortentsCueKind.NodeBreak, npc.Center);
            switch (kind)
            {
                case PortentsKind.BloodMoon:
                    Pressure = Math.Max(0, Pressure - 18);
                    ExposeTicks = Math.Max(ExposeTicks, 360);
                    break;

                case PortentsKind.DungeonRuin:
                    Pressure = Math.Max(0, Pressure - 20);
                    ExposeTicks = Math.Max(ExposeTicks, 360);
                    PortentsAnomalyNpc.SpawnHazard(
                        new EntitySource_WorldEvent("TerraFalls.PortentsZone"),
                        npc.Center, Vector2.Zero, 4, 0, EncounterSerial, ai1: 1f);
                    ApplyResonanceShock(0.10f);
                    break;

                case PortentsKind.JungleHive:
                    Pressure = Math.Max(0, Pressure - 22);
                    ExposeTicks = Math.Max(ExposeTicks, LiveNodeCount() <= 1 ? 600 : 240);
                    ApplyResonanceShock(0.09f);
                    HealNearbyParticipants(20);
                    break;

                case PortentsKind.BossEscalation:
                    Pressure = Math.Max(0, Pressure - 16);
                    ExposeTicks = Math.Max(ExposeTicks, 360);
                    PortentsAnomalyNpc.SpawnHazard(
                        new EntitySource_WorldEvent("TerraFalls.PortentsZone"),
                        npc.Center, Vector2.Zero, 4, 0, EncounterSerial, ai1: 3f);
                    break;
            }
            BroadcastState();
            return;
        }

        // Raider kill
        if (kind == PortentsKind.BossEscalation && WaveKills < WaveQuota)
        {
            WaveKills++;
            if (WaveKills >= WaveQuota)
            {
                if (Wave < MaxWaves)
                {
                    Wave++;
                    WaveKills = 0;
                    WaveQuota += 2;
                    ExposeTicks = Math.Max(ExposeTicks, 300);
                    SpawnNodes(kind, ActiveTier >= 2 ? 2 : 1);
                    EmitCue(PortentsCueKind.WaveAdvance, Anchor);
                    Words.Announce("Ascension.Portents.WarWaveAdvance", PortentsPalette.BossEscalation.Accent, Wave, MaxWaves);
                }
                else
                {
                    ExposeTicks = Math.Max(ExposeTicks, 420);
                    Words.Announce("Ascension.Portents.WarCoreOpen", PortentsPalette.BossEscalation.Accent);
                }
            }
            BroadcastState();
        }
    }

    private void ApplyResonanceShock(float lifeFraction)
    {
        NPC anomaly = ActiveAnomaly;
        if (anomaly == null || anomaly.life <= 1) return;
        int chunk = Math.Max(20, (int)(anomaly.lifeMax * lifeFraction));
        // Never rob the player of the final strike.
        int applied = Math.Min(chunk, Math.Max(0, anomaly.life - 10));
        if (applied <= 0) return;
        anomaly.life -= applied;
        anomaly.netUpdate = true;
    }

    private void HealNearbyParticipants(int amount)
    {
        float rSq = PortentsRules.ArenaRadius * PortentsRules.ArenaRadius;
        foreach (Player p in Main.ActivePlayers)
        {
            if (p.dead || p.ghost || p.DistanceSQ(Anchor) > rSq) continue;
            int heal = Math.Min(amount, p.statLifeMax2 - p.statLife);
            if (heal <= 0) continue;
            if (Main.netMode == NetmodeID.SinglePlayer)
            {
                p.Heal(heal);
            }
            else if (Main.netMode == NetmodeID.Server)
            {
                p.statLife += heal;
                NetMessage.SendData(MessageID.PlayerHeal, -1, -1, null, p.whoAmI, heal);
                NetMessage.SendData(MessageID.SyncPlayer, -1, -1, null, p.whoAmI);
            }
        }
    }

    // =========================================================================
    // Main Server/Client Tick Loop
    // =========================================================================

    public override void PostUpdateEverything()
    {
        base.PostUpdateEverything();
        if (Main.gameMenu) return;

        if (Cooldown > 0) Cooldown--;

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (Phase == PortentsPhase.Omen && Timer > 0) Timer--;
            else if (Phase == PortentsPhase.Active && AwayTicks == 0)
            {
                if (Timer > 0) Timer--;
                if (ExposeTicks > 0) ExposeTicks--;
            }
            return;
        }

        // Server / SinglePlayer authoritative logic
        if (!PortentsPermissions.Enabled)
        {
            if (Phase is PortentsPhase.Omen or PortentsPhase.Active)
                CancelActiveEncounter(null, silentIfIdle: true);
            return;
        }

        switch (Phase)
        {
            case PortentsPhase.Idle:
                TickNaturalWorldTriggers();
                break;
            case PortentsPhase.Omen:
                TickOmen();
                break;
            case PortentsPhase.Active:
                TickActiveBattle();
                break;
            case PortentsPhase.Closing:
                if (--Timer <= 0)
                {
                    ResetRuntimeState();
                    BroadcastState();
                }
                break;
        }
    }

    /// <summary>
    /// Throttled (every 15 ticks) evaluation of opt-in vanilla-world-linked triggers.
    /// Zero unbounded tile scans; strictly respects Conquest.Busy, Clean players, and server config.
    /// </summary>
    private void TickNaturalWorldTriggers()
    {
        if (ArmedMask == 0 || Cooldown > 0 || !PortentsPermissions.AutoTrigger) return;
        if (Main.GameUpdateCount % 15 != 0) return;
        if (PortentsRules.WorldBusy) return;

        foreach (Player p in Main.ActivePlayers)
        {
            if (!Conquest.Clean(p)) continue;
            int idx = p.whoAmI;
            if ((uint)idx >= Main.maxPlayers) continue;

            // 1. Pending Boss Escalation charge waiting for surface return
            if (IsArmed(PortentsKind.BossEscalation) && BossWarCharges > 0 && p.ZoneOverworldHeight)
            {
                _surfaceWaitTicks[idx] += 15;
                if (_surfaceWaitTicks[idx] >= 6 * 60 && PortentsRules.FindAnchor(p, PortentsKind.BossEscalation, out Vector2 anchor))
                {
                    _surfaceWaitTicks[idx] = 0;
                    StartOmen(p, PortentsKind.BossEscalation, anchor, 12 * 60);
                    return;
                }
            }
            else _surfaceWaitTicks[idx] = 0;

            // 2. Blood Moon Contamination (Bit 0)
            if (TryAdvanceDwell(p, idx, PortentsKind.BloodMoon, 10 * 60, 12 * 60)) return;

            // 3. Dungeon Spatial Ruins (Bit 1)
            if (TryAdvanceDwell(p, idx, PortentsKind.DungeonRuin, 9 * 60, 10 * 60)) return;

            // 4. Jungle Hive Infection (Bit 2)
            if (TryAdvanceDwell(p, idx, PortentsKind.JungleHive, 11 * 60, 10 * 60)) return;
        }
    }

    private bool TryAdvanceDwell(Player p, int playerIdx, PortentsKind kind, int dwellRequired, int omenDuration)
    {
        int slot = (int)kind;
        if (!IsArmed(kind) || !PortentsRules.ProgressionMet(kind, out _) || !PortentsRules.EnvironmentMet(p, kind, out _))
        {
            _dwellTicks[playerIdx, slot] = 0;
            return false;
        }

        _dwellTicks[playerIdx, slot] += 15;
        if (_dwellTicks[playerIdx, slot] < dwellRequired)
            return false;

        _dwellTicks[playerIdx, slot] = 0;
        if (!PortentsRules.FindAnchor(p, kind, out Vector2 anchor))
            return false;

        StartOmen(p, kind, anchor, omenDuration);
        return true;
    }

    private void TickOmen()
    {
        PortentsKind kind = (PortentsKind)ActiveKind;

        // Never compete with campaign or bosses; defer cleanly if another battle begins during omen.
        if (PortentsRules.WorldBusy || !IsArmed(kind))
        {
            CleanupEncounterEntities(EncounterSerial);
            ResetRuntimeState();
            Words.Announce("Ascension.Portents.OmenDeferred", Color.Silver, Words.Arg("Ascension.Portents.Name" + (int)kind));
            BroadcastState();
            return;
        }

        if (kind == PortentsKind.BloodMoon && (!Main.bloodMoon || Main.dayTime))
        {
            CleanupEncounterEntities(EncounterSerial);
            ResetRuntimeState();
            Words.Announce("Ascension.Portents.BloodDawn", Color.Silver);
            BroadcastState();
            return;
        }

        Player host = ((uint)_omenHost < Main.maxPlayers && Main.player[_omenHost] is { } hp && Conquest.Clean(hp))
            ? hp
            : FindNearestParticipant(Anchor);

        if (host == null || host.DistanceSQ(Anchor) > PortentsRules.ArenaRadius * PortentsRules.ArenaRadius)
        {
            if (++AwayTicks >= 180)
            {
                CleanupEncounterEntities(EncounterSerial);
                ResetRuntimeState();
                BroadcastState();
                return;
            }
            return;
        }

        AwayTicks = 0;
        if (--Timer <= 0)
        {
            BeginActiveEncounter(host, kind, Anchor);
            return;
        }

        if (++_syncTick >= 30)
        {
            _syncTick = 0;
            BroadcastState();
        }
    }

    private void TickActiveBattle()
    {
        PortentsKind kind = (PortentsKind)ActiveKind;

        // Blood Moon recedes cleanly at dawn
        if (kind == PortentsKind.BloodMoon && (Main.dayTime || !Main.bloodMoon))
        {
            CompleteEncounter(won: false, reasonKey: "Ascension.Portents.BloodDawn");
            return;
        }

        // Verify anomaly still alive
        NPC anomaly = ActiveAnomaly;
        if (anomaly == null)
        {
            CompleteEncounter(won: false, reasonKey: "Ascension.Portents.Lost");
            return;
        }

        // Participant presence / fail-safe abandonment
        int participants = CountParticipantsNear(Anchor);
        if (participants == 0)
        {
            if (++AwayTicks == 90)
                Words.Announce("Ascension.Portents.AbandonWarn", Color.Orange);
            if (AwayTicks >= PortentsRules.AbandonTicks)
            {
                CompleteEncounter(won: false, reasonKey: "Ascension.Portents.Abandoned");
                return;
            }
            if (AwayTicks % 20 == 1) BroadcastState();
            return;
        }
        AwayTicks = 0;

        if (--Timer <= 0)
        {
            CompleteEncounter(won: false, reasonKey: "Ascension.Portents.Timeout");
            return;
        }

        if (ExposeTicks > 0) ExposeTicks--;

        // Phase 2 trigger at 55% Anomaly HP
        if (!_phase2Triggered && anomaly.life * 100 <= anomaly.lifeMax * 55)
        {
            _phase2Triggered = true;
            Words.Announce("Ascension.Portents.Phase2_" + (int)kind, PortentsPalette.For(kind).Accent);
            EmitCue(PortentsCueKind.WaveAdvance, anomaly.Center);
            if (kind == PortentsKind.BloodMoon && LiveNodeCount() < 3)
                SpawnNodes(kind, 3 - LiveNodeCount());
        }

        // Node regrowth when unpunished after Expose window closes
        int nodes = LiveNodeCount();
        if (nodes == 0 && ExposeTicks == 0)
        {
            bool shouldRegrow = kind != PortentsKind.BossEscalation || WaveKills < WaveQuota;
            if (shouldRegrow && ++_nodeRespawnTick >= (kind == PortentsKind.JungleHive ? 240 : 180))
            {
                _nodeRespawnTick = 0;
                int regrowCount = kind switch
                {
                    PortentsKind.BloodMoon => _phase2Triggered ? 3 : 2,
                    PortentsKind.DungeonRuin => 2,
                    PortentsKind.JungleHive => 2,
                    _ => 1
                };
                SpawnNodes(kind, regrowCount);
                EmitCue(PortentsCueKind.OmenStart, anomaly.Center);
            }
        }
        else _nodeRespawnTick = 0;

        // Pressure buildup (Contamination / Distortion / Infection)
        if (kind != PortentsKind.BossEscalation && nodes > 0)
        {
            int interval = kind switch
            {
                PortentsKind.BloodMoon => Math.Max(42, 72 - nodes * 8),
                PortentsKind.DungeonRuin => Math.Max(52, 82 - nodes * 8),
                _ => Math.Max(34, 70 - nodes * 12)
            };
            if (kind == PortentsKind.BloodMoon && Conquest.Won(12))
                interval = (int)(interval * 1.25f);

            if (++_pressureTick >= interval)
            {
                _pressureTick = 0;
                Pressure = Math.Min(100, Pressure + 1);
                if (Pressure >= 100)
                {
                    CompleteEncounter(won: false, reasonKey: "Ascension.Portents.Overwhelmed" + (int)kind);
                    return;
                }
            }
        }
        else if (kind == PortentsKind.BossEscalation)
        {
            // Display overall escalation intensity cleanly in the bar
            float waveFrac = MaxWaves > 0 ? ((Wave - 1) + Math.Clamp(WaveKills / (float)Math.Max(1, WaveQuota), 0f, 1f)) / MaxWaves : 1f;
            Pressure = (int)Math.Clamp(waveFrac * 100f, 0f, 100f);
        }

        // Periodic thematic raider spawns (capped)
        int maxRaiders = (kind == PortentsKind.BossEscalation ? 4 : 3) + PartyScale;
        if (--_nextSpawnTick <= 0)
        {
            if (LiveRaiderCount() < maxRaiders)
                SpawnRaider(kind);
            _nextSpawnTick = Math.Max(85, 165 - ActiveTier * 18 - PartyScale * 10);
        }

        // Keep straggling raiders inside arena bounds
        if (Main.GameUpdateCount % 60 == 0)
        {
            float maxDistSq = (PortentsRules.ArenaRadius + 240f) * (PortentsRules.ArenaRadius + 240f);
            foreach (NPC n in Main.ActiveNPCs)
            {
                var tag = n.GetGlobalNPC<PortentsNpcTag>();
                if (tag.Serial == EncounterSerial && tag.Role == 0 && n.DistanceSQ(Anchor) > maxDistSq)
                    RemoveNpcImmediate(n);
            }
        }

        if (++_syncTick >= 20)
        {
            _syncTick = 0;
            BroadcastState();
        }
    }

    private void CompleteEncounter(bool won, string reasonKey)
    {
        if (ActiveKind < 0) return;

        PortentsKind kind = (PortentsKind)ActiveKind;
        Vector2 where = Anchor;
        ushort oldSerial = EncounterSerial;

        CleanupEncounterEntities(oldSerial);

        if (won)
        {
            bool anyClean = false;
            float rSq = PortentsRules.ArenaRadius * PortentsRules.ArenaRadius;
            foreach (Player p in Main.ActivePlayers)
            {
                if (p.DistanceSQ(where) <= rSq && Conquest.Clean(p))
                {
                    anyClean = true;
                    break;
                }
            }

            if (anyClean)
            {
                Conquest.Win(PortentsRules.WinBit(kind), where);
                ClearedMask |= (byte)(1 << (int)kind);

                if (kind == PortentsKind.BossEscalation)
                {
                    EscalationClears++;
                    if (BossWarCharges > 0) BossWarCharges--;
                    int nextLvl = Math.Clamp(Math.Max(EscalationLevel + 1, ActiveTier + 2), 1, 4);
                    EscalationLevel = (byte)nextLvl;
                }

                GrantVictoryRewards(kind, where);
                Words.Announce("Ascension.Portents.Victory" + (int)kind, Color.Gold,
                    Words.Text("Ascension.Portents.Name" + (int)kind), ActiveTier + 1);
                EmitCue(PortentsCueKind.Victory, where);
                Conquest.SyncWorld();
            }
            else
            {
                Words.Announce("Ascension.Portents.NoCredit", Color.LightGray);
                EmitCue(PortentsCueKind.Retreat, where);
            }
            Cooldown = 30 * 60;
        }
        else
        {
            Words.Announce(reasonKey ?? "Ascension.Portents.Lost", Color.OrangeRed,
                Words.Text("Ascension.Portents.Name" + (int)kind));
            EmitCue(PortentsCueKind.Retreat, where);
            Cooldown = 20 * 60;
        }

        Phase = PortentsPhase.Closing;
        Timer = 90;
        AnomalyIndex = -1;
        ExposeTicks = 0;
        BroadcastState();
    }

    private void GrantVictoryRewards(PortentsKind kind, Vector2 where)
    {
        float rSq = PortentsRules.ArenaRadius * PortentsRules.ArenaRadius;
        int relicType = kind switch
        {
            PortentsKind.BloodMoon => ModContent.ItemType<PortentsBloodCharm>(),
            PortentsKind.DungeonRuin => ModContent.ItemType<PortentsRuinCompass>(),
            PortentsKind.JungleHive => ModContent.ItemType<PortentsHiveFilter>(),
            _ => ModContent.ItemType<PortentsWarBanner>()
        };
        int primaryMat = kind switch
        {
            PortentsKind.BloodMoon => ModContent.ItemType<BloodEmber>(),
            PortentsKind.DungeonRuin => ModContent.ItemType<DynastySigil>(),
            PortentsKind.JungleHive => ModContent.ItemType<HiveSynapse>(),
            _ => ModContent.ItemType<RiftSeal>()
        };
        int secondaryMat = kind switch
        {
            PortentsKind.BloodMoon => ModContent.ItemType<RiftSeal>(),
            PortentsKind.DungeonRuin => ModContent.ItemType<NecrodermisShard>(),
            PortentsKind.JungleHive => ModContent.ItemType<BlightCell>(),
            _ => ModContent.ItemType<WarpEssence>()
        };

        int tierBonus = ActiveTier;
        foreach (Player p in Main.ActivePlayers)
        {
            if (p.ghost || p.DistanceSQ(where) > rSq || !Conquest.Clean(p)) continue;

            Conquest.Give(p, primaryMat, 3 + tierBonus);
            Conquest.Give(p, secondaryMat, 2 + tierBonus);
            Conquest.Give(p, ModContent.ItemType<CeramiteBar>(), 3 + tierBonus);

            if (!PlayerOwnsItem(p, relicType))
            {
                Conquest.Give(p, relicType, 1);
                Words.Tell(p, "Ascension.Portents.RelicGranted", Color.Gold,
                    Lang.GetItemName(relicType).ToNetworkText());
            }
        }
    }

    private static bool PlayerOwnsItem(Player p, int itemType)
    {
        if (p.HasItem(itemType)) return true;
        if (p.armor != null)
        {
            for (int i = 0; i < p.armor.Length; i++)
                if (p.armor[i] != null && p.armor[i].type == itemType) return true;
        }
        return false;
    }

    // =========================================================================
    // Cleanup & Participant Helpers
    // =========================================================================

    internal int CountParticipantsNear(Vector2 pos)
    {
        float rSq = PortentsRules.ArenaRadius * PortentsRules.ArenaRadius;
        int count = 0;
        foreach (Player p in Main.ActivePlayers)
            if (!p.dead && !p.ghost && p.DistanceSQ(pos) <= rSq) count++;
        return count;
    }

    internal Player FindNearestParticipant(Vector2 from)
    {
        float rSq = PortentsRules.ArenaRadius * PortentsRules.ArenaRadius;
        Player best = null;
        float bestDist = float.MaxValue;
        foreach (Player p in Main.ActivePlayers)
        {
            if (p.dead || p.ghost) continue;
            float d = p.DistanceSQ(from);
            if (d <= rSq && d < bestDist)
            {
                bestDist = d;
                best = p;
            }
        }
        return best;
    }

    private void CleanupEncounterEntities(ushort serial)
    {
        if (serial == 0 || Main.netMode == NetmodeID.MultiplayerClient) return;

        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.GetGlobalNPC<PortentsNpcTag>().Serial == serial)
                RemoveNpcImmediate(n);
        }

        CancelLocalProjectiles(serial);
        BroadcastClearHazards(serial);
    }

    private static void RemoveNpcImmediate(NPC n)
    {
        n.life = 0;
        n.active = false;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: n.whoAmI);
    }

    private static void CancelLocalProjectiles(ushort serial)
    {
        if (serial == 0) return;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (!p.TryGetGlobalProjectile<PortentsProjTag>(out var tag) || tag.Serial != serial)
                continue;
            tag.Canceled = true;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.KillProjectile, number: p.identity, number2: p.owner);
            p.Kill();
        }
    }
}
