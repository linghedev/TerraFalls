using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;

namespace Warhammer40kMod.Common.Ascension;

public sealed class ApothecarySystem : Expedition
{
    public override int Channel => ApothecaryCatalog.ChannelId;
    public override bool IsBattle => AwakeningActive;

    // Keybinds (registered cleanly on non-conflicting keys C and N)
    internal const string SkillKeyName = "Warhammer40kMod/ApothecarySkill";
    internal const string PanelKeyName = "Warhammer40kMod/ApothecaryPanel";
    internal static ModKeybind SkillKey { get; private set; }
    internal static ModKeybind PanelKey { get; private set; }

    // --- Psychic Awakening Event (Bit 21) Authoritative State ---
    public const int MaxNodes = 2;
    public const float ArenaRadius = 1480f;
    private const int MaxRitualTicks = 4 * 60 * 60; // 4-minute hard cap
    private const int AwayLimitTicks = 6 * 60;      // 6s clean withdrawal if arena deserted

    private struct ResonanceNode
    {
        public bool Active;
        public Vector2 Position;
        public float Progress; // 0..100
    }

    public bool AwakeningActive { get; private set; }
    public int AwakeningPhase { get; private set; }     // 1..3
    public int AwakeningProgress { get; private set; }  // 0..100
    public int AwakeningStability { get; private set; } // 0..100
    public int AwakeningSerial { get; private set; }
    public Vector2 AwakeningAnchor { get; private set; }
    public float PerilsTelegraphRatio { get; private set; }
    public bool WardenAlive { get; private set; }

    private readonly ResonanceNode[] _nodes = new ResonanceNode[MaxNodes];
    private int _hostSlot = -1;
    private int _ritualTicks;
    private int _awayTicks;
    private int _spawnTimer;
    private int _conduitTimer;
    private int _nodeRespawnTimer;
    private int _shearTimer;
    private bool _wardenSpawned;
    private int _syncBroadcastTimer;

    // Server/world-side character progression backup (keyed by character name, capped at 256)
    private sealed class CharRecord
    {
        public int Packed;
        public byte SelectedSkill;
        public bool FirstAwakeningBonusClaimed;
        public readonly int[] Cooldowns = new int[ApothecaryCatalog.TrackCount];
        public ulong SavedAtUpdateCount;
        public bool HasLiveTimestamp;
    }

    private const int MaxStoredChars = 256;
    private readonly Dictionary<string, CharRecord> _records = new(StringComparer.Ordinal);

    public override void Load()
    {
        SkillKey = KeybindLoader.RegisterKeybind(Mod, "ApothecarySkill", "C");
        PanelKey = KeybindLoader.RegisterKeybind(Mod, "ApothecaryPanel", "N");
    }

    public override void Unload()
    {
        SkillKey = null;
        PanelKey = null;
        ResetAwakeningState();
        _records.Clear();
    }

    public override void ClearWorld()
    {
        ResetAwakeningState();
        _records.Clear();
    }

    public override void OnWorldUnload()
    {
        CleanupAwakeningEntities();
        ResetAwakeningState();
        _records.Clear();
    }

    private void ResetAwakeningState()
    {
        AwakeningActive = false;
        AwakeningPhase = 0;
        AwakeningProgress = 0;
        AwakeningStability = 0;
        AwakeningAnchor = Vector2.Zero;
        PerilsTelegraphRatio = 0f;
        WardenAlive = false;
        _hostSlot = -1;
        _ritualTicks = 0;
        _awayTicks = 0;
        _spawnTimer = 0;
        _conduitTimer = 0;
        _nodeRespawnTimer = 0;
        _shearTimer = 0;
        _wardenSpawned = false;
        _syncBroadcastTimer = 0;
        Array.Clear(_nodes);
    }

    public bool GetNodeView(int index, out Vector2 position, out float fillRatio)
    {
        if ((uint)index < MaxNodes && _nodes[index].Active)
        {
            position = _nodes[index].Position;
            fillRatio = MathHelper.Clamp(_nodes[index].Progress / 100f, 0f, 1f);
            return true;
        }
        position = Vector2.Zero;
        fillRatio = 0f;
        return false;
    }

    internal bool HasNearbyResonanceOrConduit(Player p)
    {
        if (!AwakeningActive || p == null || !p.active)
            return false;
        for (int i = 0; i < MaxNodes; i++)
        {
            if (_nodes[i].Active && Vector2.DistanceSquared(p.Center, _nodes[i].Position) <= 185f * 185f)
                return true;
        }
        int conduitType = ModContent.NPCType<ApothecaryWarpConduit>();
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type == conduitType && Vector2.DistanceSquared(p.Center, n.Center) <= 340f * 340f)
                return true;
        }
        return false;
    }

    // --- World Persistence & Join Sync ---

    public override void SaveWorldData(TagCompound tag)
    {
        // Flush live server/SP player state (tiers, modes, bound skill, active cooldowns) before persisting.
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            foreach (Player p in Main.ActivePlayers)
            {
                if (string.IsNullOrWhiteSpace(p.name))
                    continue;
                if (Main.netMode == NetmodeID.Server && !p.GetModPlayer<ApothecaryPlayer>().RestoredOnServer)
                    continue;
                RememberPlayerRecord(p);
            }
        }

        if (_records.Count == 0)
            return;
        var list = new List<TagCompound>(_records.Count);
        Span<byte> t = stackalloc byte[ApothecaryCatalog.TrackCount];
        Span<byte> m = stackalloc byte[ApothecaryCatalog.TrackCount];
        foreach (var (name, rec) in _records)
        {
            ApothecaryCatalog.UnpackState(rec.Packed, t, m);
            int cleanPacked = ApothecaryCatalog.PackState(t, m);
            int elapsed = ComputeElapsedTicks(rec);

            list.Add(new TagCompound
            {
                ["name"] = name,
                ["packed"] = cleanPacked,
                ["skill"] = (int)rec.SelectedSkill,
                ["bonus"] = rec.FirstAwakeningBonusClaimed,
                ["cd0"] = Math.Clamp(rec.Cooldowns[0] - elapsed, 0, ApothecaryCatalog.GeneSkillCooldown),
                ["cd1"] = Math.Clamp(rec.Cooldowns[1] - elapsed, 0, ApothecaryCatalog.MeleeSkillCooldown),
                ["cd2"] = Math.Clamp(rec.Cooldowns[2] - elapsed, 0, ApothecaryCatalog.ImplantSkillCooldown),
                ["cd3"] = Math.Clamp(rec.Cooldowns[3] - elapsed, 0, ApothecaryCatalog.PsySkillCooldown)
            });
        }
        tag["apothecaryChars"] = list;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        ResetAwakeningState();
        _records.Clear();
        if (!tag.ContainsKey("apothecaryChars"))
            return;
        Span<byte> t = stackalloc byte[ApothecaryCatalog.TrackCount];
        Span<byte> m = stackalloc byte[ApothecaryCatalog.TrackCount];
        foreach (var row in tag.GetList<TagCompound>("apothecaryChars"))
        {
            string name = row.GetString("name");
            if (string.IsNullOrWhiteSpace(name) || _records.Count >= MaxStoredChars)
                continue;
            ApothecaryCatalog.UnpackState(row.GetInt("packed"), t, m);
            var rec = new CharRecord
            {
                Packed = ApothecaryCatalog.PackState(t, m),
                SelectedSkill = (byte)Math.Clamp(row.GetInt("skill"), 0, ApothecaryCatalog.TrackCount - 1),
                FirstAwakeningBonusClaimed = row.GetBool("bonus"),
                HasLiveTimestamp = false
            };
            rec.Cooldowns[0] = Math.Clamp(row.GetInt("cd0"), 0, ApothecaryCatalog.GeneSkillCooldown);
            rec.Cooldowns[1] = Math.Clamp(row.GetInt("cd1"), 0, ApothecaryCatalog.MeleeSkillCooldown);
            rec.Cooldowns[2] = Math.Clamp(row.GetInt("cd2"), 0, ApothecaryCatalog.ImplantSkillCooldown);
            rec.Cooldowns[3] = Math.Clamp(row.GetInt("cd3"), 0, ApothecaryCatalog.PsySkillCooldown);
            _records[name] = rec;
        }
    }

    public override void NetSend(BinaryWriter writer)
    {
        WriteAwakeningSnapshot(writer);
    }

    public override void NetReceive(BinaryReader reader)
    {
        ReadAwakeningSnapshot(reader);
    }

    private void WriteAwakeningSnapshot(BinaryWriter w)
    {
        w.Write(AwakeningActive);
        if (!AwakeningActive)
            return;
        w.Write((byte)AwakeningPhase);
        w.Write((byte)Math.Clamp(AwakeningProgress, 0, 100));
        w.Write((byte)Math.Clamp(AwakeningStability, 0, 100));
        w.Write((ushort)(AwakeningSerial & 0xFFFF));
        w.Write(AwakeningAnchor.X);
        w.Write(AwakeningAnchor.Y);
        w.Write((byte)Math.Clamp((int)(PerilsTelegraphRatio * 255f), 0, 255));
        w.Write(WardenAlive);
        for (int i = 0; i < MaxNodes; i++)
        {
            w.Write(_nodes[i].Active);
            if (_nodes[i].Active)
            {
                w.Write(_nodes[i].Position.X);
                w.Write(_nodes[i].Position.Y);
                w.Write((byte)Math.Clamp((int)_nodes[i].Progress, 0, 100));
            }
        }
    }

    private void ReadAwakeningSnapshot(BinaryReader r)
    {
        AwakeningActive = r.ReadBoolean();
        if (!AwakeningActive)
        {
            ResetAwakeningState();
            return;
        }
        AwakeningPhase = Math.Clamp((int)r.ReadByte(), 1, 3);
        AwakeningProgress = Math.Clamp((int)r.ReadByte(), 0, 100);
        AwakeningStability = Math.Clamp((int)r.ReadByte(), 0, 100);
        AwakeningSerial = r.ReadUInt16();
        AwakeningAnchor = new Vector2(r.ReadSingle(), r.ReadSingle());
        PerilsTelegraphRatio = r.ReadByte() / 255f;
        WardenAlive = r.ReadBoolean();
        for (int i = 0; i < MaxNodes; i++)
        {
            _nodes[i].Active = r.ReadBoolean();
            if (_nodes[i].Active)
            {
                _nodes[i].Position = new Vector2(r.ReadSingle(), r.ReadSingle());
                _nodes[i].Progress = Math.Clamp((int)r.ReadByte(), 0, 100);
            }
            else
            {
                _nodes[i].Position = Vector2.Zero;
                _nodes[i].Progress = 0f;
            }
        }
    }

    private static int ComputeElapsedTicks(CharRecord rec)
    {
        if (rec == null || !rec.HasLiveTimestamp || Main.GameUpdateCount < rec.SavedAtUpdateCount)
            return 0;
        ulong diff = Main.GameUpdateCount - rec.SavedAtUpdateCount;
        return diff >= int.MaxValue ? int.MaxValue : (int)diff;
    }

    internal void RememberPlayerRecord(Player p)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || p == null || string.IsNullOrWhiteSpace(p.name))
            return;
        var ap = p.GetModPlayer<ApothecaryPlayer>();
        if (Main.netMode == NetmodeID.Server && !ap.RestoredOnServer)
            return;
        if (!_records.TryGetValue(p.name, out var rec))
        {
            if (_records.Count >= MaxStoredChars)
                return;
            rec = new CharRecord();
            _records[p.name] = rec;
        }
        rec.Packed = ap.PackState();
        rec.SelectedSkill = (byte)ap.SelectedSkill;
        for (int i = 0; i < ApothecaryCatalog.TrackCount; i++)
            rec.Cooldowns[i] = ap.GetCooldown((ApothecaryTrack)i);
        rec.SavedAtUpdateCount = Main.GameUpdateCount;
        rec.HasLiveTimestamp = true;
    }

    /// <summary>
    /// Server-authoritative per-name restore for multiplayer: strictly applies this world's
    /// saved upgrade tiers, legitimate modes (including Dormant 0), bound skill, and remaining cooldowns.
    /// Never trusts client-supplied tiers.
    /// </summary>
    internal void RestoreWorldRecordForServerPlayer(Player p)
    {
        if (Main.netMode != NetmodeID.Server || p == null)
            return;
        var ap = p.GetModPlayer<ApothecaryPlayer>();
        if (!string.IsNullOrWhiteSpace(p.name) && _records.TryGetValue(p.name, out var rec))
        {
            int elapsed = ComputeElapsedTicks(rec);
            int cd0 = Math.Clamp(rec.Cooldowns[0] - elapsed, 0, ApothecaryCatalog.GeneSkillCooldown);
            int cd1 = Math.Clamp(rec.Cooldowns[1] - elapsed, 0, ApothecaryCatalog.MeleeSkillCooldown);
            int cd2 = Math.Clamp(rec.Cooldowns[2] - elapsed, 0, ApothecaryCatalog.ImplantSkillCooldown);
            int cd3 = Math.Clamp(rec.Cooldowns[3] - elapsed, 0, ApothecaryCatalog.PsySkillCooldown);
            ap.ApplyStateFromServer(rec.Packed, (ApothecaryTrack)rec.SelectedSkill, cd0, cd1, cd2, cd3);
        }
        else
        {
            ap.ApplyStateFromServer(0, ApothecaryTrack.Gene, 0, 0, 0, 0);
        }
        ap.RestoredOnServer = true;
    }

    /// <summary>
    /// SinglePlayer world-record restore: preserves local SP character progression while safely
    /// restoring this world's legitimate modes (including Dormant 0), bound skill, and remaining cooldowns.
    /// </summary>
    internal void RestoreSinglePlayerRecord(Player p)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || p == null || string.IsNullOrWhiteSpace(p.name))
            return;
        if (!_records.TryGetValue(p.name, out var rec))
            return;

        var ap = p.GetModPlayer<ApothecaryPlayer>();
        Span<byte> curT = stackalloc byte[ApothecaryCatalog.TrackCount];
        Span<byte> curM = stackalloc byte[ApothecaryCatalog.TrackCount];
        Span<byte> recT = stackalloc byte[ApothecaryCatalog.TrackCount];
        Span<byte> recM = stackalloc byte[ApothecaryCatalog.TrackCount];
        ApothecaryCatalog.UnpackState(ap.PackState(), curT, curM);
        ApothecaryCatalog.UnpackState(rec.Packed, recT, recM);

        for (int i = 0; i < ApothecaryCatalog.TrackCount; i++)
        {
            if (recT[i] > curT[i])
            {
                curT[i] = recT[i];
                curM[i] = recM[i];
            }
            else if (recT[i] == curT[i] && recT[i] > 0)
            {
                curM[i] = recM[i];
            }
        }

        int merged = ApothecaryCatalog.PackState(curT, curM);
        ApothecaryTrack chosenSkill = rec.SelectedSkill < ApothecaryCatalog.TrackCount && curT[rec.SelectedSkill] > 0
            ? (ApothecaryTrack)rec.SelectedSkill
            : ap.SelectedSkill;
        int elapsed = ComputeElapsedTicks(rec);
        int cd0 = Math.Clamp(rec.Cooldowns[0] - elapsed, 0, ApothecaryCatalog.GeneSkillCooldown);
        int cd1 = Math.Clamp(rec.Cooldowns[1] - elapsed, 0, ApothecaryCatalog.MeleeSkillCooldown);
        int cd2 = Math.Clamp(rec.Cooldowns[2] - elapsed, 0, ApothecaryCatalog.ImplantSkillCooldown);
        int cd3 = Math.Clamp(rec.Cooldowns[3] - elapsed, 0, ApothecaryCatalog.PsySkillCooldown);

        ap.ApplyStateFromServer(merged, chosenSkill, cd0, cd1, cd2, cd3);
        RememberPlayerRecord(p);
    }

    internal void BroadcastPlayerState(Player p, int toClient = -1)
    {
        if (Main.netMode != NetmodeID.Server || p == null || !p.active || (uint)p.whoAmI >= Main.maxPlayers)
            return;
        var ap = p.GetModPlayer<ApothecaryPlayer>();
        ModPacket pkt = Conquest.Packet(Channel);
        pkt.Write((byte)ApothecaryNetOp.SyncPlayer);
        pkt.Write((byte)p.whoAmI);
        pkt.Write((ushort)ap.PackState());
        pkt.Write((byte)ap.SelectedSkill);
        pkt.Write((ushort)ap.GetCooldown(ApothecaryTrack.Gene));
        pkt.Write((ushort)ap.GetCooldown(ApothecaryTrack.Melee));
        pkt.Write((ushort)ap.GetCooldown(ApothecaryTrack.Implant));
        pkt.Write((ushort)ap.GetCooldown(ApothecaryTrack.Psy));
        pkt.Send(toClient);
    }

    private void BroadcastAwakeningState(int toClient = -1)
    {
        if (Main.netMode != NetmodeID.Server)
            return;
        ModPacket pkt = Conquest.Packet(Channel);
        pkt.Write((byte)ApothecaryNetOp.AwakeningState);
        WriteAwakeningSnapshot(pkt);
        pkt.Send(toClient);
    }

    private void BroadcastSkillCue(Player actor, ApothecaryTrack track, int manaSpent, bool armExecution, byte mode = 0, int tier = 1)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            actor.GetModPlayer<ApothecaryPlayer>().TriggerCastVisual(track, manaSpent, armExecution);
            PlaySkillCueLocal(actor, track);
            return;
        }
        if (Main.netMode != NetmodeID.Server)
            return;
        ModPacket pkt = Conquest.Packet(Channel);
        pkt.Write((byte)ApothecaryNetOp.SkillCue);
        pkt.Write((byte)actor.whoAmI);
        pkt.Write((byte)track);
        pkt.Write((byte)Math.Clamp(manaSpent, 0, 255));
        pkt.Write(armExecution);
        pkt.Write(mode);
        pkt.Write((byte)Math.Clamp(tier, 0, ApothecaryCatalog.MaxTier));
        pkt.Send();
    }

    private void SendAuthorizedShot(Player actor, int projType, Vector2 pos, Vector2 vel, int damage, float kb, float ai0 = 0f, float ai1 = 0f)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            Projectile.NewProjectile(actor.GetSource_FromThis("wh40k_apothecary"), pos, vel, projType, damage, kb, actor.whoAmI, ai0, ai1);
            return;
        }
        if (Main.netMode != NetmodeID.Server)
            return;
        ModPacket pkt = Conquest.Packet(Channel);
        pkt.Write((byte)ApothecaryNetOp.AuthorizedShot);
        pkt.Write(projType);
        pkt.Write(pos.X);
        pkt.Write(pos.Y);
        pkt.Write(vel.X);
        pkt.Write(vel.Y);
        pkt.Write(damage);
        pkt.Write(kb);
        pkt.Write(ai0);
        pkt.Write(ai1);
        pkt.Send(actor.whoAmI);
    }

    private void BroadcastAwakeningCue(Vector2 pos, byte cueKind)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            PlayAwakeningCueLocal(pos, cueKind);
            return;
        }
        if (Main.netMode != NetmodeID.Server)
            return;
        ModPacket pkt = Conquest.Packet(Channel);
        pkt.Write((byte)ApothecaryNetOp.AwakeningCue);
        pkt.Write(pos.X);
        pkt.Write(pos.Y);
        pkt.Write(cueKind);
        pkt.Send();
    }

    // --- Client-Side Packet Receiver ---

    public override void Read(BinaryReader r)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;
        try
        {
            var op = (ApothecaryNetOp)r.ReadByte();
            switch (op)
            {
                case ApothecaryNetOp.SyncPlayer:
                {
                    byte who = r.ReadByte();
                    int packed = r.ReadUInt16();
                    byte sel = r.ReadByte();
                    int cd0 = r.ReadUInt16();
                    int cd1 = r.ReadUInt16();
                    int cd2 = r.ReadUInt16();
                    int cd3 = r.ReadUInt16();
                    if (who < Main.maxPlayers && Main.player[who] is { active: true } pl)
                        pl.GetModPlayer<ApothecaryPlayer>().ApplyStateFromServer(packed, (ApothecaryTrack)sel, cd0, cd1, cd2, cd3);
                    break;
                }
                case ApothecaryNetOp.AuthorizedShot:
                {
                    int projType = r.ReadInt32();
                    Vector2 pos = new(r.ReadSingle(), r.ReadSingle());
                    Vector2 vel = new(r.ReadSingle(), r.ReadSingle());
                    int damage = r.ReadInt32();
                    float kb = r.ReadSingle();
                    float ai0 = r.ReadSingle();
                    float ai1 = r.ReadSingle();
                    if (!IsAllowedFriendlyShot(projType) || !float.IsFinite(pos.X) || !float.IsFinite(pos.Y))
                        return;
                    Player me = Main.LocalPlayer;
                    if (me is { active: true, dead: false, ghost: false })
                        Projectile.NewProjectile(me.GetSource_FromThis("wh40k_apothecary"), pos, vel, projType, damage, kb, me.whoAmI, ai0, ai1);
                    break;
                }
                case ApothecaryNetOp.SkillCue:
                {
                    byte who = r.ReadByte();
                    var track = (ApothecaryTrack)r.ReadByte();
                    int manaSpent = r.ReadByte();
                    bool armExec = r.ReadBoolean();
                    byte mode = r.ReadByte();
                    int tier = r.ReadByte();
                    if (who < Main.maxPlayers && Main.player[who] is { active: true } pl)
                    {
                        pl.GetModPlayer<ApothecaryPlayer>().TriggerCastVisual(track, manaSpent, armExec);
                        if (pl.whoAmI == Main.myPlayer && mode > 0)
                            ApplyClientAuthorizedBuff(pl, track, mode, tier);
                        PlaySkillCueLocal(pl, track);
                    }
                    break;
                }
                case ApothecaryNetOp.AwakeningState:
                    ReadAwakeningSnapshot(r);
                    break;
                case ApothecaryNetOp.ToggleConsole:
                    ApothecaryHudSystem.TogglePanel();
                    break;
                case ApothecaryNetOp.AwakeningCue:
                {
                    Vector2 pos = new(r.ReadSingle(), r.ReadSingle());
                    byte kind = r.ReadByte();
                    PlayAwakeningCueLocal(pos, kind);
                    break;
                }
            }
        }
        catch (EndOfStreamException) { }
    }

    private static void ApplyClientAuthorizedBuff(Player pl, ApothecaryTrack track, byte mode, int tier)
    {
        switch (track)
        {
            case ApothecaryTrack.Gene:
                pl.AddBuff(ModContent.BuffType<ApothecaryGeneSurgeBuff>(), 300 + tier * 60);
                pl.ClearBuff(BuffID.Bleeding);
                pl.ClearBuff(BuffID.Poisoned);
                pl.ClearBuff(BuffID.Chilled);
                pl.ClearBuff(BuffID.BrokenArmor);
                break;
            case ApothecaryTrack.Melee:
                pl.AddBuff(ModContent.BuffType<ApothecaryReflexBuff>(), 240);
                break;
            case ApothecaryTrack.Implant:
                pl.AddBuff(ModContent.BuffType<ApothecaryOverdriveBuff>(), 360);
                if (!pl.GetModPlayer<WalkerPilot>().Driving)
                    pl.GetModPlayer<WarhammerPlayer>().PlasmaHeat = 0f;
                break;
            case ApothecaryTrack.Psy:
                if (mode == 1)
                    pl.AddBuff(ModContent.BuffType<ApothecaryPsyAegisBuff>(), 300);
                else if (mode == 3)
                    pl.AddBuff(ModContent.BuffType<ApothecaryReflexBuff>(), 240);
                break;
        }
    }

    private static bool IsAllowedFriendlyShot(int type) =>
        type == ModContent.ProjectileType<ApothecaryBioPulse>()
        || type == ModContent.ProjectileType<ApothecaryCleaveArc>()
        || type == ModContent.ProjectileType<ApothecaryArcBolt>()
        || type == ModContent.ProjectileType<ApothecaryPsyLance>()
        || type == ModContent.ProjectileType<ApothecaryPsyWave>();

    private static void PlaySkillCueLocal(Player actor, ApothecaryTrack track)
    {
        if (Main.dedServ || Main.LocalPlayer.DistanceSQ(actor.Center) > 1800f * 1800f)
            return;
        Color tint = ApothecaryCatalog.TrackColor(track);
        string sound = track switch
        {
            ApothecaryTrack.Gene => "Wave",
            ApothecaryTrack.Melee => "Cleave",
            ApothecaryTrack.Implant => "Servo",
            _ => "Warp"
        };
        BattleEffects.Play(sound, actor.Center, 0.7f, 0.08f, 2);
        BattleEffects.Burst(actor.Center, tint, 12, 4.6f);
    }

    private static void PlayAwakeningCueLocal(Vector2 pos, byte kind)
    {
        if (Main.dedServ || Main.LocalPlayer.DistanceSQ(pos) > 2200f * 2200f)
            return;
        switch (kind)
        {
            case 1: // Node Attuned
                BattleEffects.Play("Honours", pos, 0.72f, 0.18f, 2);
                BattleEffects.Burst(pos, ApothecaryCatalog.GoldHot, 18, 6.2f);
                BattleEffects.Kick(pos, 3.2f, 950f);
                break;
            case 2: // Conduit Detonated (Perils backlash)
                BattleEffects.Play("Overload", pos, 0.8f, -0.15f, 2);
                BattleEffects.Burst(pos, new Color(240, 68, 92), 20, 6.8f);
                BattleEffects.Kick(pos, 5.5f, 1100f);
                break;
            case 3: // Phase advance / Warden arrival
                BattleEffects.Play("Toll", pos, 0.85f, -0.06f, 2);
                BattleEffects.Burst(pos, ApothecaryCatalog.PsyTint, 22, 6.8f);
                BattleEffects.Kick(pos, 5.2f, 1300f);
                break;
            case 4: // Awakening Victory!
                BattleEffects.Play("Victory", pos, 0.9f, 0.05f, 2);
                BattleEffects.Burst(pos, ApothecaryCatalog.GoldHot, 28, 7.6f);
                BattleEffects.Kick(pos, 6.5f, 1500f);
                break;
        }
    }

    // --- Localized Status API for Parent Atlas & /tf status ---

    public override string Status(Player p, int value)
    {
        if (AwakeningActive && (value == 0 || value == 5))
            return Words.Text("Ascension.Apothecary.Status.Awakening", AwakeningPhase, AwakeningProgress, AwakeningStability);

        if (p == null || !p.active)
            return Words.Text("Ascension.Apothecary.Title");

        var ap = p.GetModPlayer<ApothecaryPlayer>();
        if (value is >= 1 and <= 4)
        {
            var track = (ApothecaryTrack)(value - 1);
            int tier = ap.GetTier(track);
            string mode = ApothecaryCatalog.ModeName(track, ap.GetMode(track));
            if (tier >= ApothecaryCatalog.MaxTier)
                return Words.Text("Ascension.Apothecary.Status.TrackMax", ApothecaryCatalog.TrackName(track), mode);
            if (track == ApothecaryTrack.Psy && tier == 0 && !Conquest.Won(ApothecaryCatalog.AwakeningBit))
                return Words.Text("Ascension.Apothecary.Status.PsyNeedRite", ApothecaryCatalog.TrackName(track));
            string cost = ApothecaryCatalog.FormatCostList(ApothecaryCatalog.UpgradeCost(track, tier + 1), p);
            return Words.Text("Ascension.Apothecary.Status.TrackNext", ApothecaryCatalog.TrackName(track), tier, ApothecaryCatalog.MaxTier, mode, cost);
        }

        if (value == 5)
        {
            return Conquest.Won(ApothecaryCatalog.AwakeningBit)
                ? Words.Text("Ascension.Apothecary.Status.AwakeningDone")
                : Words.Text("Ascension.Apothecary.Status.AwakeningReady");
        }

        string psyFlag = Conquest.Won(ApothecaryCatalog.AwakeningBit) || ap.IsAwakened
            ? Words.Text("Ascension.Apothecary.AwakenedShort")
            : Words.Text("Ascension.Apothecary.DormantShort");
        return Words.Text(
            "Ascension.Apothecary.Status.Summary",
            ap.GetTier(ApothecaryTrack.Gene),
            ap.GetTier(ApothecaryTrack.Melee),
            ap.GetTier(ApothecaryTrack.Implant),
            ap.GetTier(ApothecaryTrack.Psy),
            psyFlag);
    }

    // --- Server / SP Authoritative Action Dispatcher ---

    public override void Handle(Player p, int action, int value, Vector2 aim)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || p is not { active: true, dead: false, ghost: false })
            return;

        if (Main.netMode == NetmodeID.Server && !p.GetModPlayer<ApothecaryPlayer>().RestoredOnServer)
            RestoreWorldRecordForServerPlayer(p);

        switch ((ApothecaryAction)action)
        {
            case ApothecaryAction.StatusReport:
                HandleStatusReport(p);
                break;
            case ApothecaryAction.UpgradeTrack:
                HandleUpgradeTrack(p, value);
                break;
            case ApothecaryAction.SetMode:
                HandleSetMode(p, value);
                break;
            case ApothecaryAction.CycleMode:
                HandleCycleMode(p, value);
                break;
            case ApothecaryAction.SelectActiveSkill:
                HandleSelectSkill(p, value);
                break;
            case ApothecaryAction.CastSkill:
                HandleCastSkill(p, value, aim);
                break;
            case ApothecaryAction.StartAwakening:
                HandleStartAwakening(p);
                break;
            case ApothecaryAction.RitualPulse:
                HandleRitualPulse(p);
                break;
            case ApothecaryAction.AbortAwakening:
                HandleAbortAwakening(p);
                break;
            case ApothecaryAction.ToggleConsole:
                HandleToggleConsole(p);
                break;
            case ApothecaryAction.SyncRestore:
                HandleSyncRestore(p, value);
                break;
        }
    }

    private void HandleStatusReport(Player p)
    {
        Words.Tell(p, "Ascension.Apothecary.Chat.Header", ApothecaryCatalog.GoldHot, Status(p, 0));
        Words.Tell(p, "Ascension.Apothecary.Chat.LabLine", Color.LightSkyBlue, ApothecaryCatalog.LabHintForPlayer(p));
    }

    private void HandleToggleConsole(Player p)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            ApothecaryHudSystem.TogglePanel();
        }
        else if (Main.netMode == NetmodeID.Server)
        {
            ModPacket pkt = Conquest.Packet(Channel);
            pkt.Write((byte)ApothecaryNetOp.ToggleConsole);
            pkt.Send(p.whoAmI);
        }
    }

    private void HandleSyncRestore(Player p, int packed)
    {
        // Server owns all upgrade tiers, modes, and cooldowns per character name.
        // Client SyncRestore(99) is strictly a read-only resync request; never trust `packed` to raise tiers.
        if (Main.netMode != NetmodeID.Server)
            return;

        var ap = p.GetModPlayer<ApothecaryPlayer>();
        if (!ap.RestoredOnServer)
            RestoreWorldRecordForServerPlayer(p);
        BroadcastPlayerState(p, p.whoAmI);
    }

    private void HandleUpgradeTrack(Player p, int value)
    {
        if ((uint)value >= ApothecaryCatalog.TrackCount)
            return;
        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Core.EndDrill", Color.Orange);
            return;
        }

        var track = (ApothecaryTrack)value;
        var ap = p.GetModPlayer<ApothecaryPlayer>();
        int curTier = ap.GetTier(track);
        if (curTier >= ApothecaryCatalog.MaxTier)
        {
            Words.Tell(p, "Ascension.Apothecary.Error.AlreadyMax", Color.Gold, ApothecaryCatalog.TrackName(track));
            return;
        }

        // Psychic Tier 1 requires completing the Psychic Awakening Event (Bit 21) first!
        if (track == ApothecaryTrack.Psy && curTier == 0 && !Conquest.Won(ApothecaryCatalog.AwakeningBit))
        {
            Words.Tell(p, "Ascension.Apothecary.Error.NeedAwakening", ApothecaryCatalog.PsyTint);
            return;
        }

        // Smart Lab Requirement check (Factory or Chapel or ImperialForge + matching bench)
        ApothecaryLab lab = ApothecaryCatalog.RequiredLab(track);
        if (!ApothecaryCatalog.HasLabAccess(p, lab, out _))
        {
            Words.Tell(p, "Ascension.Apothecary.Error.NeedLab", Color.Orange, ApothecaryCatalog.LabName(lab));
            return;
        }

        int nextTier = curTier + 1;
        ApothecaryCost[] costs = ApothecaryCatalog.UpgradeCost(track, nextTier);
        if (!ApothecaryCatalog.TryConsumeMaterials(p, costs))
        {
            Words.Tell(p, "Ascension.Apothecary.Error.NeedMaterials", Color.Orange, ApothecaryCatalog.FormatCostList(costs, p));
            return;
        }

        ap.SetTierAndDefaultMode(track, (byte)nextTier);
        RememberPlayerRecord(p);
        BroadcastPlayerState(p);
        BroadcastSkillCue(p, track, 0, armExecution: false);
        Words.Tell(p, "Ascension.Apothecary.Chat.Upgraded", ApothecaryCatalog.TrackColor(track),
            ApothecaryCatalog.TrackName(track), nextTier, ApothecaryCatalog.ModeName(track, ap.GetMode(track)));
    }

    private void HandleSetMode(Player p, int value)
    {
        int trackIdx = (value >> 2) & 0x3;
        int mode = value & 0x3;
        if ((uint)trackIdx >= ApothecaryCatalog.TrackCount)
            return;

        var track = (ApothecaryTrack)trackIdx;
        var ap = p.GetModPlayer<ApothecaryPlayer>();
        if (mode > 0 && ap.GetTier(track) == 0)
        {
            Words.Tell(p, "Ascension.Apothecary.Error.TrackLocked", Color.Orange, ApothecaryCatalog.TrackName(track));
            return;
        }

        ap.SetModeAuthoritative(track, (byte)mode);
        RememberPlayerRecord(p);
        BroadcastPlayerState(p);
        Words.Tell(p, "Ascension.Apothecary.Chat.ModeSwitched", ApothecaryCatalog.TrackColor(track),
            ApothecaryCatalog.TrackName(track), ApothecaryCatalog.ModeName(track, ap.GetMode(track)));
    }

    private void HandleCycleMode(Player p, int value)
    {
        if ((uint)value >= ApothecaryCatalog.TrackCount)
            return;
        var track = (ApothecaryTrack)value;
        var ap = p.GetModPlayer<ApothecaryPlayer>();
        if (ap.GetTier(track) == 0)
        {
            Words.Tell(p, "Ascension.Apothecary.Error.TrackLocked", Color.Orange, ApothecaryCatalog.TrackName(track));
            return;
        }
        int cur = ap.GetMode(track);
        int max = ApothecaryCatalog.MaxMode(track);
        int next = cur >= max ? 0 : cur + 1;
        HandleSetMode(p, (value << 2) | next);
    }

    private void HandleSelectSkill(Player p, int value)
    {
        if ((uint)value >= ApothecaryCatalog.TrackCount)
            return;
        var track = (ApothecaryTrack)value;
        var ap = p.GetModPlayer<ApothecaryPlayer>();
        if (!ap.SelectSkillAuthoritative(track))
        {
            Words.Tell(p, "Ascension.Apothecary.Error.TrackLocked", Color.Orange, ApothecaryCatalog.TrackName(track));
            return;
        }
        RememberPlayerRecord(p);
        BroadcastPlayerState(p);
        Words.Tell(p, "Ascension.Apothecary.Chat.SkillBound", ApothecaryCatalog.TrackColor(track), ApothecaryCatalog.TrackName(track));
    }

    private void HandleCastSkill(Player p, int value, Vector2 aim)
    {
        var ap = p.GetModPlayer<ApothecaryPlayer>();
        ApothecaryTrack track = value == 4 ? ap.SelectedSkill : (uint)value < ApothecaryCatalog.TrackCount ? (ApothecaryTrack)value : ap.SelectedSkill;

        int tier = ap.GetTier(track);
        int mode = ap.GetMode(track);
        if (tier <= 0)
        {
            Words.Tell(p, "Ascension.Apothecary.Error.TrackLocked", Color.Orange, ApothecaryCatalog.TrackName(track));
            return;
        }
        if (mode <= 0)
        {
            Words.Tell(p, "Ascension.Apothecary.Error.TrackDormant", Color.Orange, ApothecaryCatalog.TrackName(track));
            return;
        }

        int cd = ap.GetCooldown(track);
        if (cd > 0)
        {
            Words.Tell(p, "Ascension.Apothecary.Error.Cooling", Color.Orange, (cd + 59) / 60);
            return;
        }

        int fallbackDir = p.direction == 0 ? 1 : p.direction;
        Vector2 dir = (aim - p.Center).SafeNormalize(Vector2.UnitX * fallbackDir);

        switch (track)
        {
            case ApothecaryTrack.Gene:
            {
                p.AddBuff(ModContent.BuffType<ApothecaryGeneSurgeBuff>(), 300 + tier * 60);
                p.ClearBuff(BuffID.Bleeding);
                p.ClearBuff(BuffID.Poisoned);
                p.ClearBuff(BuffID.Chilled);
                p.ClearBuff(BuffID.BrokenArmor);
                int dmg = Math.Max(15, (int)p.GetTotalDamage(DamageClass.Generic).ApplyTo(45 + tier * 24));
                SendAuthorizedShot(p, ModContent.ProjectileType<ApothecaryBioPulse>(), p.Center, Vector2.Zero, dmg, 7.5f);
                ap.SetCooldown(track, ApothecaryCatalog.GeneSkillCooldown);
                RememberPlayerRecord(p);
                BroadcastPlayerState(p);
                BroadcastSkillCue(p, track, 0, armExecution: false, mode: (byte)mode, tier: tier);
                break;
            }
            case ApothecaryTrack.Melee:
            {
                p.AddBuff(ModContent.BuffType<ApothecaryReflexBuff>(), 240);
                int dmg = Math.Max(20, (int)p.GetTotalDamage(DamageClass.Melee).ApplyTo(58 + tier * 32));
                SendAuthorizedShot(p, ModContent.ProjectileType<ApothecaryCleaveArc>(), p.Center + dir * 20f, dir * 15f, dmg, 6.5f);
                ap.SetCooldown(track, ApothecaryCatalog.MeleeSkillCooldown);
                RememberPlayerRecord(p);
                BroadcastPlayerState(p);
                BroadcastSkillCue(p, track, 0, armExecution: true, mode: (byte)mode, tier: tier);
                break;
            }
            case ApothecaryTrack.Implant:
            {
                var pilot = p.GetModPlayer<WalkerPilot>();
                if (pilot.Driving)
                {
                    pilot.Heat = Math.Max(0, pilot.Heat - 60);
                    pilot.Battery = Math.Min(WalkerPilot.FullCharge, pilot.Battery + 350);
                }
                else
                {
                    p.GetModPlayer<WarhammerPlayer>().PlasmaHeat = 0f;
                }
                p.AddBuff(ModContent.BuffType<ApothecaryOverdriveBuff>(), 360);
                int dmg = Math.Max(20, (int)p.GetTotalDamage(DamageClass.Ranged).ApplyTo(54 + tier * 30));
                SendAuthorizedShot(p, ModContent.ProjectileType<ApothecaryArcBolt>(), p.Center + dir * 18f, dir * 15.5f, dmg, 4.5f);
                ap.SetCooldown(track, ApothecaryCatalog.ImplantSkillCooldown);
                RememberPlayerRecord(p);
                BroadcastPlayerState(p);
                BroadcastSkillCue(p, track, 0, armExecution: false, mode: (byte)mode, tier: tier);
                break;
            }
            case ApothecaryTrack.Psy:
            {
                if (p.statMana < ApothecaryCatalog.PsySkillManaCost)
                {
                    Words.Tell(p, "Ascension.Apothecary.Error.NeedMana", ApothecaryCatalog.PsyTint, ApothecaryCatalog.PsySkillManaCost);
                    return;
                }
                p.statMana -= ApothecaryCatalog.PsySkillManaCost;
                p.manaRegenDelay = (int)p.maxRegenDelay;

                int magicDmg = Math.Max(20, (int)p.GetTotalDamage(DamageClass.Magic).ApplyTo(56 + tier * 34));
                if (mode == 1) // Telekinesis Aegis Pulse (clears hostile projectiles + DR buff)
                {
                    p.AddBuff(ModContent.BuffType<ApothecaryPsyAegisBuff>(), 300);
                    SendAuthorizedShot(p, ModContent.ProjectileType<ApothecaryPsyWave>(), p.Center, Vector2.Zero, magicDmg, 9f, 1f);
                }
                else if (mode == 2) // Pyromancy Soulfire Lance
                {
                    SendAuthorizedShot(p, ModContent.ProjectileType<ApothecaryPsyLance>(), p.Center + dir * 20f, dir * 16.5f, (int)(magicDmg * 1.25f), 5.5f);
                }
                else // Divination Prescient Ward
                {
                    p.AddBuff(ModContent.BuffType<ApothecaryReflexBuff>(), 240);
                    SendAuthorizedShot(p, ModContent.ProjectileType<ApothecaryPsyWave>(), p.Center, Vector2.Zero, (int)(magicDmg * 0.72f), 3f, 3f);
                }

                ap.SetCooldown(track, ApothecaryCatalog.PsySkillCooldown);
                RememberPlayerRecord(p);
                BroadcastPlayerState(p);
                BroadcastSkillCue(p, track, ApothecaryCatalog.PsySkillManaCost, armExecution: false, mode: (byte)mode, tier: tier);
                break;
            }
        }
    }

    // =========================================================================
    // Psychic Awakening Special Interactive Event (Bit 21)
    // =========================================================================

    internal static Vector2 ClampToSafeWorld(Vector2 pos)
    {
        float minX = 40f * 16f;
        float maxX = Math.Max(minX, (Main.maxTilesX - 40f) * 16f);
        float minY = 36f * 16f;
        float maxY = Math.Max(minY, (Main.maxTilesY - 40f) * 16f);
        return new Vector2(MathHelper.Clamp(pos.X, minX, maxX), MathHelper.Clamp(pos.Y, minY, maxY));
    }

    private static bool IsSafeAwakeningAnchor(Vector2 anchor) =>
        float.IsFinite(anchor.X) && float.IsFinite(anchor.Y)
        && anchor.Y >= 36f * 16f
        && anchor.Y < Main.worldSurface * 16f;

    private static bool TryResolveAwakeningAnchor(Player p, bool atChapelLandmark, out Vector2 anchor)
    {
        if (Crusade.Ground(p.Bottom, out anchor, 44, 74, 10, 26) && IsSafeAwakeningAnchor(anchor))
            return true;

        // If standing near the generated Site(1) Cathedral center (including sky-fallback variants on small/old worlds),
        // safely anchor at Site(1)'s arrival pad ground when local player footing is slightly offset.
        if (atChapelLandmark)
        {
            Vector2 site1 = Conquest.Site(1);
            if (site1 != Vector2.Zero && p.DistanceSQ(site1) <= 360f * 360f)
            {
                if (Crusade.Ground(site1, out anchor, 44, 74, 10, 26) && IsSafeAwakeningAnchor(anchor))
                    return true;
                if (Crusade.Ground(site1, out anchor, 36, 58, 12, 26) && IsSafeAwakeningAnchor(anchor))
                    return true;
            }
        }

        anchor = Vector2.Zero;
        return false;
    }

    private void HandleStartAwakening(Player p)
    {
        if (AwakeningActive)
        {
            Words.Tell(p, "Ascension.Apothecary.Error.RiteAlreadyActive", ApothecaryCatalog.PsyTint);
            return;
        }
        if (Conquest.Busy || !Conquest.Clean(p))
        {
            Words.Tell(p, "Campaign.Busy", Color.Orange);
            return;
        }
        if (!ApothecaryCatalog.HasLabAccess(p, ApothecaryLab.Chapel, out bool atChapelLandmark))
        {
            Words.Tell(p, "Ascension.Apothecary.Error.RiteNeedChapel", Color.Orange);
            return;
        }
        // Allow Overworld surface OR ZoneSkyHeight when standing at the generated Site(1) Chapel landmark
        // (covers sky-fallback Cathedral placement on small or retrofitted old worlds).
        bool validHeight = p.ZoneOverworldHeight || (p.ZoneSkyHeight && atChapelLandmark);
        if (!validHeight || !TryResolveAwakeningAnchor(p, atChapelLandmark, out Vector2 anchor))
        {
            Words.Tell(p, "Campaign.NoGround", Color.Orange);
            return;
        }

        ApothecaryCost[] offering = ApothecaryCatalog.AwakeningOffering();
        if (!ApothecaryCatalog.TryConsumeMaterials(p, offering))
        {
            Words.Tell(p, "Ascension.Apothecary.Error.NeedMaterials", Color.Orange, ApothecaryCatalog.FormatCostList(offering, p));
            return;
        }

        ResetAwakeningState();
        AwakeningActive = true;
        AwakeningPhase = 1;
        AwakeningProgress = 0;
        AwakeningStability = 100;
        AwakeningSerial = (AwakeningSerial + 1) & 0x7FFF;
        if (AwakeningSerial == 0) AwakeningSerial = 1;
        AwakeningAnchor = anchor;
        _hostSlot = p.whoAmI;
        _spawnTimer = 90;
        _conduitTimer = 420;
        _nodeRespawnTimer = 60;
        _shearTimer = 240;

        // Spawn persistent world-space visual anchor projectile
        Projectile.NewProjectile(
            p.GetSource_Misc("wh40k_apothecary_rite"),
            anchor,
            Vector2.Zero,
            ModContent.ProjectileType<ApothecaryRitualAnchor>(),
            0,
            0f,
            Main.myPlayer,
            AwakeningSerial);

        SpawnResonanceNode(0);
        BroadcastAwakeningState();
        BroadcastAwakeningCue(anchor, 3);
        Words.Announce("Ascension.Apothecary.AwakeningStart", ApothecaryCatalog.PsyTint);
    }

    private void HandleRitualPulse(Player p)
    {
        if (!AwakeningActive || p.DistanceSQ(AwakeningAnchor) > ArenaRadius * ArenaRadius)
            return;

        var ap = p.GetModPlayer<ApothecaryPlayer>();
        if (!ap.CanUseRitualPulse())
            return;

        // Priority 1: Surge-Attune a nearby Harmonic Resonance Node (+55% instant attunement)
        for (int i = 0; i < MaxNodes; i++)
        {
            if (!_nodes[i].Active)
                continue;
            if (Vector2.DistanceSquared(p.Center, _nodes[i].Position) <= 185f * 185f)
            {
                ap.MarkRitualPulseUsed();
                _nodes[i].Progress += 55f;
                if (_nodes[i].Progress >= 100f)
                    CompleteResonanceNode(i, p);
                else
                    BroadcastAwakeningState();
                return;
            }
        }

        // Priority 2: Disrupt a nearby Perils Conduit (deal heavy disruption damage & push back charge)
        int conduitType = ModContent.NPCType<ApothecaryWarpConduit>();
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type != conduitType || (int)n.ai[0] != AwakeningSerial)
                continue;
            if (Vector2.DistanceSquared(p.Center, n.Center) <= 340f * 340f)
            {
                ap.MarkRitualPulseUsed();
                n.ai[1] = Math.Max(0f, n.ai[1] - 90f);
                n.SimpleStrikeNPC(65, p.Center.X < n.Center.X ? 1 : -1, crit: true, knockBack: 0f);
                BroadcastAwakeningCue(n.Center, 1);
                return;
            }
        }
    }

    private void HandleAbortAwakening(Player p)
    {
        if (!AwakeningActive)
            return;
        if (p.whoAmI != _hostSlot && CountNearbyParticipants() > 1)
        {
            Words.Tell(p, "Ascension.Apothecary.Error.HostOnlyAbort", Color.Orange);
            return;
        }
        EndAwakening(won: false, "Ascension.Apothecary.AwakeningAborted");
    }

    public override void PostUpdateWorld()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !AwakeningActive)
            return;

        _ritualTicks++;
        if (_ritualTicks >= MaxRitualTicks)
        {
            EndAwakening(won: false, "Ascension.Apothecary.AwakeningFailed");
            return;
        }

        int participants = CountNearbyParticipants();
        if (participants <= 0)
        {
            _awayTicks++;
            if (_awayTicks >= AwayLimitTicks)
            {
                EndAwakening(won: false, "Ascension.Apothecary.AwakeningWithdrawn");
                return;
            }
        }
        else
        {
            _awayTicks = 0;
        }

        // Update Harmonic Resonance Nodes (players stand inside 64px ring to charge smoothly)
        int activeNodes = 0;
        for (int i = 0; i < MaxNodes; i++)
        {
            if (!_nodes[i].Active)
                continue;
            activeNodes++;
            Player attuner = FindPlayerInNode(_nodes[i].Position, 76f);
            if (attuner != null)
            {
                _nodes[i].Progress += 0.92f; // ~1.8s continuous stand-in capture
                if (_nodes[i].Progress >= 100f)
                    CompleteResonanceNode(i, attuner);
            }
            else if (_nodes[i].Progress > 0f)
            {
                _nodes[i].Progress = Math.Max(0f, _nodes[i].Progress - 0.15f);
            }
        }

        // Respawn Harmonic Nodes so player always has interactive objectives
        int desiredNodes = AwakeningPhase >= 2 ? 2 : 1;
        if (activeNodes < desiredNodes)
        {
            if (--_nodeRespawnTimer <= 0)
            {
                for (int i = 0; i < MaxNodes; i++)
                {
                    if (!_nodes[i].Active)
                    {
                        SpawnResonanceNode(i);
                        _nodeRespawnTimer = 150;
                        break;
                    }
                }
            }
        }

        // Track Perils Conduit telegraph ratio & Warden life
        UpdateConduitAndWardenTelemetry();

        // Spawn Warp Echo apparitions (capped to avoid flood)
        if (--_spawnTimer <= 0)
        {
            int maxEchoes = AwakeningPhase switch { 1 => 3, 2 => 4, _ => 3 } + Math.Min(2, Math.Max(0, participants - 1));
            if (CountRitualNpcs(ModContent.NPCType<ApothecaryWarpEcho>()) < maxEchoes)
                SpawnWarpEcho();
            _spawnTimer = AwakeningPhase switch { 1 => 210, 2 => 165, _ => 210 };
        }

        // Spawn interactive Perils Conduits during Phase 1 late & Phases 2-3
        if (--_conduitTimer <= 0)
        {
            if (CountRitualNpcs(ModContent.NPCType<ApothecaryWarpConduit>()) < 1)
                SpawnPerilsConduit();
            _conduitTimer = AwakeningPhase == 1 ? 660 : 540;
        }

        // Phase 2-3 telegraphed Astral Shear strikes on active participant
        if (AwakeningPhase >= 2 && --_shearTimer <= 0)
        {
            Player prey = PickNearbyParticipant();
            if (prey != null)
            {
                Vector2 shearCenter = ClampToSafeWorld(new Vector2(prey.Center.X, prey.Bottom.Y - 180f));
                Projectile.NewProjectile(
                    prey.GetSource_Misc("wh40k_apothecary_rite"),
                    shearCenter,
                    Vector2.Zero,
                    ModContent.ProjectileType<ApothecaryWarpShear>(),
                    AwakeningPhase >= 3 ? 30 : 24,
                    2f,
                    Main.myPlayer,
                    0f,
                    0f,
                    AwakeningSerial);
            }
            _shearTimer = AwakeningPhase >= 3 ? 210 : 270;
        }

        // Check phase transitions
        if (AwakeningPhase == 1 && AwakeningProgress >= 35)
        {
            AwakeningPhase = 2;
            BroadcastAwakeningCue(AwakeningAnchor, 3);
            Words.Announce("Ascension.Apothecary.AwakeningPhase2", ApothecaryCatalog.PsyTint);
            BroadcastAwakeningState();
        }
        else if (AwakeningPhase == 2 && AwakeningProgress >= 75)
        {
            AwakeningPhase = 3;
            SpawnAstralWarden();
            BroadcastAwakeningCue(AwakeningAnchor, 3);
            Words.Announce("Ascension.Apothecary.AwakeningPhase3", ApothecaryCatalog.GoldHot);
            BroadcastAwakeningState();
        }

        // Victory check: Phase 3 reached, Warden defeated, and Progress >= 100
        if (AwakeningPhase == 3 && _wardenSpawned && !WardenAlive && AwakeningProgress >= 100)
        {
            EndAwakening(won: true, "Ascension.Apothecary.AwakeningWon");
            return;
        }

        // Stability failure check
        if (AwakeningStability <= 0)
        {
            EndAwakening(won: false, "Ascension.Apothecary.AwakeningFailed");
            return;
        }

        // Throttled periodic state broadcast (every 10 ticks)
        if (++_syncBroadcastTimer >= 10)
        {
            _syncBroadcastTimer = 0;
            BroadcastAwakeningState();
        }
    }

    internal void OnRitualNpcKilled(NPC npc, bool isConduit, bool isWarden)
    {
        if (!AwakeningActive || (int)npc.ai[0] != AwakeningSerial)
            return;

        if (isWarden)
        {
            WardenAlive = false;
            AwakeningProgress = Math.Min(100, AwakeningProgress + 25);
            if (AwakeningProgress >= 100)
            {
                EndAwakening(won: true, "Ascension.Apothecary.AwakeningWon");
                return;
            }
            BroadcastAwakeningState();
            return;
        }

        if (isConduit)
        {
            // Sanctioning Backlash: shattering a Perils Conduit surges progress + heals & restores mana to participants!
            AwakeningProgress = Math.Min(AwakeningPhase < 3 ? 99 : 100, AwakeningProgress + 15);
            AwakeningStability = Math.Min(100, AwakeningStability + 12);
            foreach (Player p in Main.ActivePlayers)
            {
                if (p.dead || p.ghost || p.DistanceSQ(AwakeningAnchor) > ArenaRadius * ArenaRadius)
                    continue;
                p.Heal(25);
                p.statMana = Math.Min(p.statManaMax2, p.statMana + 40);
            }
            BroadcastAwakeningCue(npc.Center, 1);
            BroadcastAwakeningState();
            return;
        }

        // Warp Echo kill: modest steady ritual progress
        int cap = AwakeningPhase == 3 && WardenAlive ? 95 : 100;
        AwakeningProgress = Math.Min(cap, AwakeningProgress + 5);
        BroadcastAwakeningState();
    }

    internal void OnConduitDetonated(Vector2 where)
    {
        if (!AwakeningActive)
            return;
        AwakeningStability = Math.Max(0, AwakeningStability - 28);
        BroadcastAwakeningCue(where, 2);
        Words.Announce("Ascension.Apothecary.PerilsSurge", new Color(244, 86, 108));
        if (AwakeningStability <= 0)
            EndAwakening(won: false, "Ascension.Apothecary.AwakeningFailed");
        else
            BroadcastAwakeningState();
    }

    private void CompleteResonanceNode(int idx, Player attuner)
    {
        Vector2 pos = _nodes[idx].Position;
        _nodes[idx].Active = false;
        _nodes[idx].Progress = 0f;

        int cap = AwakeningPhase == 3 && WardenAlive ? 95 : 100;
        AwakeningProgress = Math.Min(cap, AwakeningProgress + 18);
        AwakeningStability = Math.Min(100, AwakeningStability + 10);

        if (attuner is { active: true, dead: false })
            attuner.AddBuff(ModContent.BuffType<ApothecaryPsyAegisBuff>(), 180);

        // Harmonic shockwave pushes/damages nearby Warp Echoes
        int echoType = ModContent.NPCType<ApothecaryWarpEcho>();
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type == echoType && (int)n.ai[0] == AwakeningSerial && Vector2.DistanceSquared(pos, n.Center) <= 320f * 320f)
                n.SimpleStrikeNPC(55, pos.X < n.Center.X ? 1 : -1, crit: false, knockBack: 6f);
        }

        BroadcastAwakeningCue(pos, 1);
        BroadcastAwakeningState();
    }

    private void SpawnResonanceNode(int slot)
    {
        float side = slot == 0 ? (Main.rand.NextBool() ? -1f : 1f) : (_nodes[0].Active && _nodes[0].Position.X < AwakeningAnchor.X ? 1f : -1f);
        float dist = Main.rand.NextFloat(210f, 360f);
        Vector2 probe = ClampToSafeWorld(AwakeningAnchor + new Vector2(side * dist, -20f));
        if (!Crusade.Ground(probe, out Vector2 floor, 32, 48, 12, 24))
        {
            Vector2 nearProbe = ClampToSafeWorld(AwakeningAnchor + new Vector2(side * 150f, -20f));
            if (!Crusade.Ground(nearProbe, out floor, 32, 48, 12, 24))
                floor = AwakeningAnchor + new Vector2(side * 180f, -32f);
        }
        _nodes[slot] = new ResonanceNode
        {
            Active = true,
            Position = ClampToSafeWorld(floor - Vector2.UnitY * 26f),
            Progress = 0f
        };
    }

    private void SpawnWarpEcho()
    {
        float side = Main.rand.NextBool() ? -1f : 1f;
        Vector2 pos = ClampToSafeWorld(AwakeningAnchor + new Vector2(side * Main.rand.NextFloat(280f, 480f), -Main.rand.NextFloat(90f, 210f)));
        int idx = NPC.NewNPC(new EntitySource_Misc("wh40k_apothecary_rite"), (int)pos.X, (int)pos.Y,
            ModContent.NPCType<ApothecaryWarpEcho>(), ai0: AwakeningSerial);
        if (idx < Main.maxNPCs)
            Main.npc[idx].netUpdate = true;
    }

    private void SpawnPerilsConduit()
    {
        float side = Main.rand.NextBool() ? -1f : 1f;
        Vector2 pos = ClampToSafeWorld(AwakeningAnchor + new Vector2(side * Main.rand.NextFloat(190f, 340f), -Main.rand.NextFloat(80f, 150f)));
        int idx = NPC.NewNPC(new EntitySource_Misc("wh40k_apothecary_rite"), (int)pos.X, (int)pos.Y,
            ModContent.NPCType<ApothecaryWarpConduit>(), ai0: AwakeningSerial);
        if (idx < Main.maxNPCs)
            Main.npc[idx].netUpdate = true;
    }

    private void SpawnAstralWarden()
    {
        _wardenSpawned = true;
        WardenAlive = true;
        Vector2 pos = ClampToSafeWorld(AwakeningAnchor + new Vector2(0f, -180f));
        int idx = NPC.NewNPC(new EntitySource_Misc("wh40k_apothecary_rite"), (int)pos.X, (int)pos.Y,
            ModContent.NPCType<ApothecaryAstralWarden>(), ai0: AwakeningSerial);
        if (idx < Main.maxNPCs)
            Main.npc[idx].netUpdate = true;
    }

    private void UpdateConduitAndWardenTelemetry()
    {
        int conduitType = ModContent.NPCType<ApothecaryWarpConduit>();
        int wardenType = ModContent.NPCType<ApothecaryAstralWarden>();
        float maxCharge = 0f;
        bool wardenFound = false;

        foreach (NPC n in Main.ActiveNPCs)
        {
            if ((int)n.ai[0] != AwakeningSerial)
                continue;
            if (n.type == conduitType)
                maxCharge = Math.Max(maxCharge, MathHelper.Clamp(n.ai[1] / ApothecaryWarpConduit.ChargeMax, 0f, 1f));
            else if (n.type == wardenType)
                wardenFound = true;
        }
        PerilsTelegraphRatio = maxCharge;
        if (_wardenSpawned)
            WardenAlive = wardenFound;
    }

    private void EndAwakening(bool won, string messageKey)
    {
        Vector2 where = AwakeningAnchor;
        CleanupAwakeningEntities();

        if (won)
        {
            bool anyClean = false;
            foreach (Player p in Main.ActivePlayers)
            {
                if (!Conquest.Clean(p) || p.DistanceSQ(where) > ArenaRadius * ArenaRadius)
                    continue;
                anyClean = true;

                var ap = p.GetModPlayer<ApothecaryPlayer>();
                if (Main.netMode == NetmodeID.Server && !ap.RestoredOnServer)
                    RestoreWorldRecordForServerPlayer(p);
                bool firstPersonal = ap.GetTier(ApothecaryTrack.Psy) == 0;
                if (firstPersonal)
                    ap.SetTierAndDefaultMode(ApothecaryTrack.Psy, 1);

                RememberPlayerRecord(p);
                if (!string.IsNullOrWhiteSpace(p.name) && _records.TryGetValue(p.name, out var rec) && !rec.FirstAwakeningBonusClaimed)
                {
                    rec.FirstAwakeningBonusClaimed = true;
                    Conquest.Give(p, ModContent.ItemType<RiftSeal>(), 1);
                }
                BroadcastPlayerState(p);
            }

            if (anyClean)
                Conquest.Win(ApothecaryCatalog.AwakeningBit, where);
            BroadcastAwakeningCue(where, 4);
        }

        ResetAwakeningState();
        BroadcastAwakeningState();
        Words.Announce(messageKey, won ? ApothecaryCatalog.GoldHot : Color.Orange);
    }

    private void CleanupAwakeningEntities()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int echoType = ModContent.NPCType<ApothecaryWarpEcho>();
        int conduitType = ModContent.NPCType<ApothecaryWarpConduit>();
        int wardenType = ModContent.NPCType<ApothecaryAstralWarden>();

        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type == echoType || n.type == conduitType || n.type == wardenType)
            {
                n.life = 0;
                n.active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: n.whoAmI);
            }
        }

        int boltType = ModContent.ProjectileType<ApothecaryWarpBolt>();
        int shearType = ModContent.ProjectileType<ApothecaryWarpShear>();
        int anchorType = ModContent.ProjectileType<ApothecaryRitualAnchor>();
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.type == boltType || proj.type == shearType || proj.type == anchorType)
            {
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.KillProjectile, number: proj.identity, number2: proj.owner);
                proj.Kill();
            }
        }
    }

    private int CountNearbyParticipants()
    {
        int n = 0;
        float rSq = ArenaRadius * ArenaRadius;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!p.dead && !p.ghost && p.DistanceSQ(AwakeningAnchor) <= rSq)
                n++;
        }
        return n;
    }

    private Player PickNearbyParticipant()
    {
        float rSq = ArenaRadius * ArenaRadius;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!p.dead && !p.ghost && p.DistanceSQ(AwakeningAnchor) <= rSq)
                return p;
        }
        return null;
    }

    private static Player FindPlayerInNode(Vector2 nodeCenter, float radius)
    {
        float rSq = radius * radius;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!p.dead && !p.ghost && Vector2.DistanceSquared(p.Center, nodeCenter) <= rSq)
                return p;
        }
        return null;
    }

    private int CountRitualNpcs(int npcType)
    {
        int count = 0;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.type == npcType && (int)n.ai[0] == AwakeningSerial)
                count++;
        }
        return count;
    }
}
