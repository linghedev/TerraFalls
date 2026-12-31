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
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

public sealed class EnvoysSystem : Expedition
{
    public const int ChannelId = 2;
    public const int ActionInteract = 0;
    public const int ActionFieldSignal = 1;
    public const int ActionBriefing = 2;

    private const byte OpProgress = 1;
    private const byte OpConsumeSync = 2;
    private const byte OpFeedbackFx = 3;
    private const byte OpFullPlayerSync = 4;

    private const byte FxAccept = 1;
    private const byte FxTurnIn = 2;
    private const byte FxPing = 3;
    private const byte FxEpilogue = 4;
    private const byte FxSignal = 5;

    private const float SpawnRangeSq = 1850f * 1850f;
    private const float DespawnRangeSq = 2450f * 2450f;
    private const float InteractRange = 260f;

    private static readonly int[] ReconFactions = [1, 4, 7, 22, 23];
    private static readonly int[] SignalFactions = [14, 16, 17, 27, 31, 33];
    internal static readonly int[] HuntFactions = [2, 11, 12, 19, 20, 29];

    private readonly Dictionary<string, byte[]> _progress = new(StringComparer.Ordinal);
    private readonly ulong[] _actionGate = new ulong[Main.maxPlayers];
    private readonly bool[] _playerSynced = new bool[Main.maxPlayers];
    private readonly byte[,] _signalDwell = new byte[Main.maxPlayers, EnvoysCatalog.Count];
    private readonly int[] _activeEnvoyIdx = new int[EnvoysCatalog.Count];
    private readonly List<EnvoysSlotDelta> _consumeScratch = new(8);

    public static EnvoysSystem Instance => ModContent.GetInstance<EnvoysSystem>();

    public EnvoysSystem()
    {
        Array.Fill(_activeEnvoyIdx, -1);
    }

    public override int Channel => ChannelId;
    public override bool IsBattle => false;

    public override void ClearWorld()
    {
        _progress.Clear();
        Array.Clear(_actionGate);
        Array.Clear(_playerSynced);
        Array.Clear(_signalDwell);
        Array.Fill(_activeEnvoyIdx, -1);
    }

    public override void OnWorldUnload() => ClearWorld();

    public override void SaveWorldData(TagCompound tag)
    {
        List<TagCompound> entries = [];
        foreach (var (name, row) in _progress)
        {
            if (string.IsNullOrEmpty(name) || row == null || row.Length != EnvoysCatalog.Count)
                continue;
            bool any = false;
            for (int i = 0; i < row.Length; i++)
            {
                if (row[i] != 0) { any = true; break; }
            }
            if (!any) continue;
            byte[] copy = new byte[EnvoysCatalog.Count];
            Array.Copy(row, copy, EnvoysCatalog.Count);
            entries.Add(new TagCompound { ["n"] = name, ["d"] = copy });
        }
        if (entries.Count > 0)
            tag["envoysProgress"] = entries;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        _progress.Clear();
        if (!tag.ContainsKey("envoysProgress")) return;
        IList<TagCompound> entries = tag.GetList<TagCompound>("envoysProgress");
        if (entries == null) return;
        for (int i = 0; i < entries.Count && i < 256; i++)
        {
            TagCompound e = entries[i];
            string name = e.GetString("n");
            byte[] data = e.GetByteArray("d");
            if (string.IsNullOrEmpty(name) || data == null || data.Length == 0) continue;
            byte[] row = new byte[EnvoysCatalog.Count];
            Array.Copy(data, row, Math.Min(data.Length, EnvoysCatalog.Count));
            _progress[name] = row;
        }
    }

    public override void NetSend(BinaryWriter writer)
    {
        int count = Math.Min(_progress.Count, 255);
        writer.Write((byte)count);
        int written = 0;
        foreach (var (name, row) in _progress)
        {
            if (written >= count) break;
            writer.Write(name ?? "");
            for (int i = 0; i < EnvoysCatalog.Count; i++)
                writer.Write(i < row.Length ? row[i] : (byte)0);
            written++;
        }
    }

    public override void NetReceive(BinaryReader reader)
    {
        try
        {
            _progress.Clear();
            int count = reader.ReadByte();
            for (int c = 0; c < count; c++)
            {
                string name = reader.ReadString();
                byte[] row = new byte[EnvoysCatalog.Count];
                for (int i = 0; i < EnvoysCatalog.Count; i++)
                    row[i] = reader.ReadByte();
                if (!string.IsNullOrEmpty(name))
                    _progress[name] = row;
            }
        }
        catch (EndOfStreamException) { /* Ignore truncated sync */ }
    }

    public byte GetProgress(Player p, int f)
    {
        if (p == null || string.IsNullOrEmpty(p.name) || (uint)f >= EnvoysCatalog.Count)
            return 0;
        return _progress.TryGetValue(p.name, out byte[] row) ? row[f] : (byte)0;
    }

    internal void SetProgressServer(Player p, int f, byte value, byte fxKind)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || p == null || string.IsNullOrEmpty(p.name) || (uint)f >= EnvoysCatalog.Count)
            return;
        if (!_progress.TryGetValue(p.name, out byte[] row))
        {
            row = new byte[EnvoysCatalog.Count];
            _progress[p.name] = row;
        }
        if (row[f] == value) return;
        row[f] = value;

        if (Main.netMode == NetmodeID.Server)
        {
            ModPacket pkt = Conquest.Packet(Channel);
            pkt.Write(OpProgress);
            pkt.Write((byte)p.whoAmI);
            pkt.Write((byte)f);
            pkt.Write(value);
            pkt.Write(fxKind);
            pkt.Send();
        }
        else if (fxKind > 0)
        {
            PlayLocalFeedback(f, fxKind, p.Center, isActor: true);
        }
    }

    // --- Expedition Contract: Handle (Server / SinglePlayer Only) ---

    public override void Handle(Player p, int action, int value, Vector2 aim)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || p == null || !p.active || p.dead || p.ghost)
            return;
        if ((uint)value >= EnvoysCatalog.Count)
        {
            Words.Tell(p, "Ascension.Envoys.InvalidFaction", Color.Orange, EnvoysCatalog.Count - 1);
            return;
        }

        int f = value;
        if (action == ActionBriefing)
        {
            Words.Tell(p, "Ascension.Envoys.StatusEcho", Conquest.Tint(f),
                Words.Arg($"Ascension.Envoys.Name.{f:D2}"), Conquest.FactionTag(f), Status(p, f));
            return;
        }

        if (Main.GameUpdateCount < _actionGate[p.whoAmI])
            return;
        _actionGate[p.whoAmI] = Main.GameUpdateCount + 12;

        if (action == ActionFieldSignal)
        {
            HandleFieldSignal(p, f);
            return;
        }

        if (action != ActionInteract)
            return;

        if (!IsNearEnvoy(p, f, InteractRange))
        {
            Words.Tell(p, "Ascension.Envoys.TooFar", Color.Orange,
                Words.Arg($"Ascension.Envoys.Name.{f:D2}"), Conquest.FactionTag(f), Words.Arg($"Ascension.Envoys.Site.{Conquest.Home(f)}"));
            return;
        }

        int rank = Conquest.Rank(p, f);
        Vector2 fxPos = GetEnvoyAnchor(f, p.Center);

        if (rank == 0)
        {
            if (!Conquest.Clean(p))
            {
                Words.Tell(p, "Ascension.Core.EndDrill", Color.Orange);
                return;
            }
            if (Conquest.Advance(p, f, 0))
            {
                Words.Tell(p, "Ascension.Envoys.Accepted", Conquest.Tint(f),
                    Words.Arg($"Ascension.Envoys.Name.{f:D2}"), Conquest.FactionTag(f));
                Words.Tell(p, $"Ascension.Envoys.Mission.{f:D2}", Color.LightYellow);
                SendFeedbackFx(p, f, FxAccept, fxPos);
            }
            return;
        }

        if (rank == 1)
        {
            if (!Conquest.Clean(p))
            {
                Words.Tell(p, "Ascension.Core.EndDrill", Color.Orange);
                return;
            }
            byte prog = GetProgress(p, f);
            if (!EnvoysCatalog.IsObjectiveMet(p, f, prog, out bool favBlocked))
            {
                if (favBlocked)
                    Words.Tell(p, "Ascension.Envoys.Hint.Unfavorite", Color.Orange);
                else
                    Words.Tell(p, "Ascension.Envoys.NotReady", Color.Orange,
                        EnvoysCatalog.FormatActiveHint(p, f, prog));
                return;
            }

            if (Conquest.Advance(p, f, 1))
            {
                // Spend only stackable supplies for delivery missions, with full MP inventory sync.
                if (EnvoysCatalog.All[f].Kind == EnvoysMissionKind.DeliverSupplies)
                {
                    EnvoysCatalog.SpendSupplies(p, f, _consumeScratch);
                    SyncSpentSlotsToOwner(p, _consumeScratch);
                }

                Words.Tell(p, $"Ascension.Envoys.Return.{f:D2}", Conquest.Tint(f));
                if (Mobilization.TrialRequirement(f) is string gate)
                    Words.Tell(p, gate, Color.Gold);
                else
                    Words.Tell(p, "Ascension.Envoys.TrialReadyNotice", Color.Gold, Conquest.FactionTag(f), f);
                SendFeedbackFx(p, f, FxTurnIn, fxPos);
            }
            return;
        }

        if (rank == 2)
        {
            if (Mobilization.TrialRequirement(f) is string requirement)
            {
                Words.Tell(p,requirement,Color.Gold);
                return;
            }
            Words.Tell(p, "Ascension.Envoys.TrialInstruct", Conquest.Tint(f),
                Words.Arg($"Ascension.Envoys.Name.{f:D2}"), Conquest.FactionTag(f), f);
            SendFeedbackFx(p, f, FxPing, fxPos);
            return;
        }

        // Rank 3+: Epilogue
        Words.Tell(p, $"Ascension.Envoys.Epilogue.{f:D2}", Conquest.Tint(f));
        SendFeedbackFx(p, f, FxEpilogue, fxPos);
    }

    private void HandleFieldSignal(Player p, int f)
    {
        if (!Conquest.Clean(p))
        {
            Words.Tell(p, "Ascension.Core.EndDrill", Color.Orange);
            return;
        }
        int rank = Conquest.Rank(p, f);
        if (rank == 0)
        {
            Words.Tell(p, "Ascension.Envoys.NeedAcceptFirst", Color.Orange,
                Words.Arg($"Ascension.Envoys.Name.{f:D2}"), Words.Arg($"Ascension.Envoys.Site.{Conquest.Home(f)}"));
            return;
        }
        if (rank >= 2)
        {
            Words.Tell(p, "Ascension.Envoys.StatusEcho", Conquest.Tint(f),
                Words.Arg($"Ascension.Envoys.Name.{f:D2}"), Conquest.FactionTag(f), Status(p, f));
            return;
        }
        byte cur = GetProgress(p, f);
        if (!EnvoysCatalog.IsSignalMission(f))
        {
            Words.Tell(p, "Ascension.Envoys.NotSignalMission", Color.Orange,
                EnvoysCatalog.FormatActiveHint(p, f, cur));
            return;
        }
        if (EnvoysCatalog.IsObjectiveMet(p, f, cur, out _))
        {
            Words.Tell(p, "Ascension.Envoys.Hint.Ready", Color.LightGreen,
                Words.Arg($"Ascension.Envoys.Name.{f:D2}"), Words.Arg($"Ascension.Envoys.Site.{Conquest.Home(f)}"));
            return;
        }

        byte next = EnvoysCatalog.EvaluateSignalCondition(p, f, cur);
        if (next != cur)
        {
            CompleteSignalStep(p, f, next);
        }
        else
        {
            Words.Tell(p, "Ascension.Envoys.SignalNotInRange", Color.Orange,
                EnvoysCatalog.FormatActiveHint(p, f, cur));
        }
    }

    private void CompleteSignalStep(Player p, int f, byte nextVal)
    {
        SetProgressServer(p, f, nextVal, FxSignal);
        if (EnvoysCatalog.IsObjectiveMet(p, f, nextVal, out _))
        {
            Words.Tell(p, "Ascension.Envoys.SignalLocked", Color.LightGreen,
                Words.Arg($"Ascension.Envoys.Name.{f:D2}"), Words.Arg($"Ascension.Envoys.Site.{Conquest.Home(f)}"));
        }
        else
        {
            Words.Tell(p, "Ascension.Envoys.SignalPartial", Color.LightSkyBlue,
                EnvoysCatalog.FormatActiveHint(p, f, nextVal));
        }
    }

    // --- Expedition Contract: Status (Smart Hint for Atlas & Dialogue) ---

    public override string Status(Player p, int value)
    {
        if (p == null || (uint)value >= EnvoysCatalog.Count) return "";
        int f = value;
        int rank = Conquest.Rank(p, f);
        string name = EnvoysCatalog.CharName(f);
        string site = EnvoysCatalog.SiteName(Conquest.Home(f));

        return rank switch
        {
            0 => Words.Text("Ascension.Envoys.Status.New", name, site),
            1 => EnvoysCatalog.FormatActiveHint(p, f, GetProgress(p, f)),
            2 when Mobilization.TrialRequirement(f) is string requirement => Words.Text(requirement),
            2 => Words.Text("Ascension.Envoys.Status.Trial", name, f),
            _ => Words.Text("Ascension.Envoys.Status.Cleared", name)
        };
    }

    // --- Expedition Contract: Read (Client Only) ---

    public override void Read(BinaryReader reader)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        try
        {
            byte op = reader.ReadByte();
            switch (op)
            {
                case OpProgress:
                {
                    byte who = reader.ReadByte();
                    byte f = reader.ReadByte();
                    byte val = reader.ReadByte();
                    byte fx = reader.ReadByte();
                    if (who < Main.maxPlayers && f < EnvoysCatalog.Count)
                    {
                        Player pl = Main.player[who];
                        if (pl != null && !string.IsNullOrEmpty(pl.name))
                        {
                            if (!_progress.TryGetValue(pl.name, out byte[] row))
                            {
                                row = new byte[EnvoysCatalog.Count];
                                _progress[pl.name] = row;
                            }
                            row[f] = val;
                        }
                        if (who == Main.myPlayer && fx > 0)
                            PlayLocalFeedback(f, fx, Main.LocalPlayer.Center, isActor: true);
                    }
                    break;
                }
                case OpConsumeSync:
                {
                    byte count = reader.ReadByte();
                    Player local = Main.LocalPlayer;
                    for (int i = 0; i < count; i++)
                    {
                        byte slot = reader.ReadByte();
                        int itemType = reader.ReadInt32();
                        int take = reader.ReadInt32();
                        ApplyClientConsume(local, slot, itemType, take);
                    }
                    break;
                }
                case OpFeedbackFx:
                {
                    byte who = reader.ReadByte();
                    byte f = reader.ReadByte();
                    byte fx = reader.ReadByte();
                    float x = reader.ReadSingle();
                    float y = reader.ReadSingle();
                    if (f < EnvoysCatalog.Count)
                        PlayLocalFeedback(f, fx, new Vector2(x, y), isActor: who == Main.myPlayer);
                    break;
                }
                case OpFullPlayerSync:
                {
                    string name = reader.ReadString();
                    byte[] row = new byte[EnvoysCatalog.Count];
                    for (int i = 0; i < EnvoysCatalog.Count; i++)
                        row[i] = reader.ReadByte();
                    if (!string.IsNullOrEmpty(name))
                        _progress[name] = row;
                    break;
                }
            }
        }
        catch (EndOfStreamException) { /* Ignore truncated payload */ }
    }

    private static void ApplyClientConsume(Player local, byte preferredSlot, int itemType, int take)
    {
        if (local?.inventory == null || itemType <= 0 || take <= 0) return;
        int remaining = take;

        // First try the exact slot deducted on the server
        if (preferredSlot < Math.Min(58, local.inventory.Length))
        {
            Item it = local.inventory[preferredSlot];
            if (it != null && !it.IsAir && !it.favorited && it.type == itemType)
            {
                int cut = Math.Min(it.stack, remaining);
                it.stack -= cut;
                if (it.stack <= 0) it.TurnToAir();
                remaining -= cut;
                NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, Main.myPlayer, preferredSlot, it.prefix);
            }
        }

        // Fallback scan if player shifted stacks mid-packet
        int maxSlot = Math.Min(58, local.inventory.Length);
        for (int i = 0; i < maxSlot && remaining > 0; i++)
        {
            Item it = local.inventory[i];
            if (it == null || it.IsAir || it.favorited || it.type != itemType) continue;
            int cut = Math.Min(it.stack, remaining);
            it.stack -= cut;
            if (it.stack <= 0) it.TurnToAir();
            remaining -= cut;
            NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, Main.myPlayer, i, it.prefix);
        }
    }

    private void SyncSpentSlotsToOwner(Player p, List<EnvoysSlotDelta> deltas)
    {
        if (Main.netMode != NetmodeID.Server || deltas.Count == 0) return;
        for (int i = 0; i < deltas.Count; i++)
        {
            byte slot = deltas[i].Slot;
            NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, p.whoAmI, slot, p.inventory[slot].prefix);
        }
        ModPacket pkt = Conquest.Packet(Channel);
        pkt.Write(OpConsumeSync);
        pkt.Write((byte)Math.Min(deltas.Count, 255));
        for (int i = 0; i < deltas.Count && i < 255; i++)
        {
            pkt.Write(deltas[i].Slot);
            pkt.Write(deltas[i].ItemType);
            pkt.Write(deltas[i].Taken);
        }
        pkt.Send(toClient: p.whoAmI);
    }

    private void SendFeedbackFx(Player actor, int f, byte fxKind, Vector2 where)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            ModPacket pkt = Conquest.Packet(Channel);
            pkt.Write(OpFeedbackFx);
            pkt.Write((byte)actor.whoAmI);
            pkt.Write((byte)f);
            pkt.Write(fxKind);
            pkt.Write(where.X);
            pkt.Write(where.Y);
            pkt.Send();
        }
        else
        {
            PlayLocalFeedback(f, fxKind, where, isActor: actor.whoAmI == Main.myPlayer);
        }
    }

    private static void PlayLocalFeedback(int f, byte fxKind, Vector2 where, bool isActor)
    {
        if (Main.dedServ || Main.gameMenu) return;
        Color accent = EnvoysCatalog.GetPalette(f).Accent;
        string cue = fxKind switch
        {
            FxAccept => "Ready",
            FxTurnIn => "Honours",
            FxSignal => "Lock",
            FxEpilogue => "Victory",
            _ => "Step"
        };
        BattleEffects.Play(cue, where, fxKind == FxTurnIn ? 0.72f : 0.56f);
        if (!BattleEffects.Reduced && Main.LocalPlayer.DistanceSQ(where) < 1600f * 1600f)
            BattleEffects.Burst(where - new Vector2(0f, 22f), accent, fxKind == FxTurnIn ? 14 : 8, 3.6f);

        // Live-refresh open NPC chat dialogue on the acting client when server confirms step
        if (isActor && Main.LocalPlayer is { active: true, talkNPC: >= 0 } lp
            && lp.talkNPC < Main.maxNPCs
            && Main.npc[lp.talkNPC].active
            && Main.npc[lp.talkNPC].ModNPC is EnvoysEmissary talking
            && talking.FactionId == f)
        {
            Main.npcChatText = talking.GetChat();
        }
    }

    // --- World Update: Conditional Spawning, Cleanup, Recon & Auto-Signal ---

    public override void PostUpdateWorld()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;

        ulong tick = Main.GameUpdateCount;

        // Sync newly connected/rejoined players on server
        if (Main.netMode == NetmodeID.Server && tick % 30 == 0)
            SyncNewPlayersOnServer();

        // Conditional spawn & cleanup of 34 envoys near Conquest.Post(f)
        if (tick % 20 == 0)
            MaintainEnvoys();

        // Field recon & auto-signal dwell tracking
        if (tick % 15 == 0)
            UpdateFieldObjectives();
    }

    private void SyncNewPlayersOnServer()
    {
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (p == null || !p.active)
            {
                _playerSynced[i] = false;
                continue;
            }
            if (_playerSynced[i] || string.IsNullOrEmpty(p.name)) continue;
            _playerSynced[i] = true;
            if (_progress.TryGetValue(p.name, out byte[] row))
            {
                ModPacket pkt = Conquest.Packet(Channel);
                pkt.Write(OpFullPlayerSync);
                pkt.Write(p.name);
                for (int f = 0; f < EnvoysCatalog.Count; f++)
                    pkt.Write(row[f]);
                pkt.Send(toClient: i);
            }
        }
    }

    private void MaintainEnvoys()
    {
        int envoyType = ModContent.NPCType<EnvoysEmissary>();

        // 1. Rebuild index map & clean up invalid/duplicate/out-of-range envoys
        Array.Fill(_activeEnvoyIdx, -1);
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.type != envoyType) continue;
            int f = (int)MathF.Round(npc.ai[0]);
            Vector2 post = (uint)f < EnvoysCatalog.Count ? Conquest.Post(f) : Vector2.Zero;
            bool duplicate = (uint)f < EnvoysCatalog.Count && _activeEnvoyIdx[f] >= 0;

            if (post == Vector2.Zero || duplicate || !AnyPlayerWithin(post, DespawnRangeSq))
            {
                npc.active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npc.whoAmI);
                continue;
            }

            _activeEnvoyIdx[f] = npc.whoAmI;
        }

        // 2. Spawn missing envoys whose post has an active player nearby
        for (int f = 0; f < EnvoysCatalog.Count; f++)
        {
            if (_activeEnvoyIdx[f] >= 0) continue;
            Vector2 post = Conquest.Post(f);
            if (post == Vector2.Zero || !AnyPlayerWithin(post, SpawnRangeSq)) continue;

            int idx = NPC.NewNPC(
                new EntitySource_WorldEvent("wh40k_envoy"),
                (int)post.X, (int)post.Y, envoyType, ai0: f);
            if (idx >= 0 && idx < Main.maxNPCs)
            {
                Main.npc[idx].Bottom = post;
                Main.npc[idx].velocity = Vector2.Zero;
                Main.npc[idx].netUpdate = true;
                _activeEnvoyIdx[f] = idx;
            }
        }
    }

    private void UpdateFieldObjectives()
    {
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!Conquest.Clean(p)) continue;

            // Recon missions
            for (int r = 0; r < ReconFactions.Length; r++)
            {
                int f = ReconFactions[r];
                if (Conquest.Rank(p, f) != 1) continue;
                byte cur = GetProgress(p, f);
                if (EnvoysCatalog.IsObjectiveMet(p, f, cur, out _)) continue;
                byte next = EnvoysCatalog.EvaluateReconMask(p, f, cur);
                if (next == cur) continue;

                SetProgressServer(p, f, next, FxSignal);
                if (EnvoysCatalog.IsObjectiveMet(p, f, next, out _))
                {
                    Words.Tell(p, "Ascension.Envoys.ReconDone", Color.LightGreen,
                        Words.Arg($"Ascension.Envoys.Name.{f:D2}"), Words.Arg($"Ascension.Envoys.Site.{Conquest.Home(f)}"));
                }
                else
                {
                    Words.Tell(p, "Ascension.Envoys.ReconPartial", Color.LightSkyBlue,
                        EnvoysCatalog.FormatActiveHint(p, f, next));
                }
            }

            // Field Signal auto-dwell (2 seconds = 8 checks * 15 ticks)
            for (int s = 0; s < SignalFactions.Length; s++)
            {
                int f = SignalFactions[s];
                if (Conquest.Rank(p, f) != 1)
                {
                    _signalDwell[i, f] = 0;
                    continue;
                }
                byte cur = GetProgress(p, f);
                if (EnvoysCatalog.IsObjectiveMet(p, f, cur, out _))
                {
                    _signalDwell[i, f] = 0;
                    continue;
                }
                byte next = EnvoysCatalog.EvaluateSignalCondition(p, f, cur);
                if (next != cur)
                {
                    _signalDwell[i, f]++;
                    if (_signalDwell[i, f] >= 8)
                    {
                        _signalDwell[i, f] = 0;
                        CompleteSignalStep(p, f, next);
                    }
                }
                else
                {
                    _signalDwell[i, f] = 0;
                }
            }
        }
    }

    private static bool AnyPlayerWithin(Vector2 point, float rangeSq)
    {
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (p != null && p.active && p.DistanceSQ(point) <= rangeSq)
                return true;
        }
        return false;
    }

    private bool IsNearEnvoy(Player p, int f, float range)
    {
        if (Conquest.At(p, f, range)) return true;
        int idx = (uint)f < EnvoysCatalog.Count ? _activeEnvoyIdx[f] : -1;
        if (idx >= 0 && idx < Main.maxNPCs)
        {
            NPC n = Main.npc[idx];
            if (n.active && n.ModNPC is EnvoysEmissary em && em.FactionId == f
                && p.DistanceSQ(n.Center) <= range * range)
                return true;
        }
        return false;
    }

    private Vector2 GetEnvoyAnchor(int f, Vector2 fallback)
    {
        Vector2 post = Conquest.Post(f);
        return post != Vector2.Zero ? post : fallback;
    }
}

public sealed class EnvoysKillTracker : GlobalNPC
{
    public override void OnKill(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || npc == null) return;
        if (npc.friendly || npc.SpawnedFromStatue || npc.CountsAsACritter || npc.lifeMax <= 5) return;

        EnvoysSystem sys = EnvoysSystem.Instance;
        if (sys == null) return;

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!Conquest.Clean(p)) continue;
            if (npc.lastInteraction != i && p.DistanceSQ(npc.Center) > 1200f * 1200f) continue;

            for (int h = 0; h < EnvoysSystem.HuntFactions.Length; h++)
            {
                int f = EnvoysSystem.HuntFactions[h];
                if (Conquest.Rank(p, f) != 1) continue;
                byte target = EnvoysCatalog.All[f].TargetCount;
                byte cur = sys.GetProgress(p, f);
                if (cur >= target) continue;
                if (!EnvoysCatalog.MatchesFieldHunt(p, npc, f)) continue;

                byte next = (byte)Math.Min(target, cur + 1);
                bool done = next >= target;
                sys.SetProgressServer(p, f, next, done ? (byte)5 : (byte)0);

                if (done)
                {
                    Words.Tell(p, "Ascension.Envoys.HuntDone", Color.LightGreen,
                        Words.Arg($"Ascension.Envoys.Name.{f:D2}"), Words.Arg($"Ascension.Envoys.Site.{Conquest.Home(f)}"));
                }
                else if (next == 1 || next == target / 2)
                {
                    Words.Tell(p, "Ascension.Envoys.HuntProgress", Color.LightSkyBlue,
                        Words.Arg($"Ascension.Envoys.Name.{f:D2}"), next, target);
                }
            }
        }
    }
}
