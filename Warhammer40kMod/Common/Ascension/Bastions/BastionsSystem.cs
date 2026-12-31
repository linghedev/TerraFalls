using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Module Bastions (Channel 1):
/// - Generates 5 permanent monumental landmarks containing 34 individualized faction chambers during WorldGen.
/// - Handles opt-in old-world retrofit via Channel 1, Action 0, Value = siteId (0..4) for ABSENT sites only.
/// - Persists and network-synchronizes BastionMap positions without ever re-generating on world load.
/// - Synchronizes only changed tile chunks on multiplayer servers after retrofit placement.
/// </summary>
public sealed class BastionsSystem : Expedition
{
    public override int Channel => 1;

    private const int RetrofitCooldownTicks = 60;
    private const int SyncChunksPerTick = 6;
    private const int ImmediateSyncChunks = 4;

    private readonly Queue<Rectangle> _dirtySyncQueue = new();
    private int _retrofitCooldown;

    public override void ClearWorld()
    {
        base.ClearWorld();
        BastionMap.Clear();
        _dirtySyncQueue.Clear();
        _retrofitCooldown = 0;
    }

    public override void OnWorldUnload()
    {
        BastionMap.Clear();
        _dirtySyncQueue.Clear();
        _retrofitCooldown = 0;
        base.OnWorldUnload();
    }

    // =========================================================================
    // WORLD GENERATION (Permanent main-world placement during new world creation)
    // =========================================================================

    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
    {
        int index = tasks.FindIndex(pass => pass.Name.Equals("Final Cleanup", StringComparison.Ordinal));
        if (index < 0)
            index = tasks.Count;

        tasks.Insert(index, new PassLegacy("Ascension Bastions", GenerateBastionsPass, 140.0));
    }

    private void GenerateBastionsPass(GenerationProgress progress, GameConfiguration configuration)
    {
        BastionMap.Clear();
        progress.Message = Words.Text("Ascension.Bastions.GenPass");

        for (int siteId = 0; siteId < BastionMap.SiteCount; siteId++)
        {
            progress.Set(siteId / (float)BastionMap.SiteCount);
            if (BastionPlacement.TryPlaceForWorldGen(siteId, WorldGen.genRand, out BastionPlacementResult placed))
            {
                BastionMap.RegisterSite(
                    placed.SiteId,
                    placed.SiteFeet,
                    placed.Bounds,
                    placed.SkyVariant,
                    placed.PostFeet);
            }
        }

        progress.Set(1f);
    }

    // =========================================================================
    // PERSISTENCE (No recurring generation on load!)
    // =========================================================================

    public override void SaveWorldData(TagCompound tag) => BastionMap.SaveTo(tag);

    public override void LoadWorldData(TagCompound tag)
    {
        _dirtySyncQueue.Clear();
        _retrofitCooldown = 0;
        BastionMap.LoadFrom(tag);
    }

    // =========================================================================
    // NETWORKING (Initial join/rejoin via NetSend/NetReceive + immediate server->client Read)
    // =========================================================================

    public override void NetSend(BinaryWriter writer) => BastionMap.WriteTo(writer);

    public override void NetReceive(BinaryReader reader)
    {
        try
        {
            BastionMap.ReadFrom(reader);
        }
        catch (EndOfStreamException)
        {
            // Ignore malformed or truncated snapshot packets safely.
        }
    }

    public override void Read(BinaryReader r)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;

        try
        {
            BastionMap.ReadFrom(r);
        }
        catch (EndOfStreamException)
        {
            // Ignore malformed module packet safely.
        }
    }

    private void BroadcastMap()
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        ModPacket packet = Conquest.Packet(Channel);
        BastionMap.WriteTo(packet);
        packet.Send();
    }

    // =========================================================================
    // EXPEDITION COMMAND HANDLING (Channel 1, Action 0, Value = siteId 0..4)
    // =========================================================================

    public override void Handle(Player p, int action, int value, Vector2 aim)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (p is not { active: true, dead: false, ghost: false })
            return;

        if (action != 0)
            return;

        if ((uint)value >= BastionMap.SiteCount)
        {
            Words.Tell(p, "Ascension.Bastions.InvalidSite", Color.Orange);
            return;
        }

        if (BastionMap.HasSite(value))
        {
            Words.Tell(p, "Ascension.Bastions.AlreadyPresent", Color.LightGray, SiteDisplayName(value));
            return;
        }

        if (Conquest.Busy)
        {
            Words.Tell(p, "Ascension.Bastions.Busy", Color.Orange);
            return;
        }

        if (_retrofitCooldown > 0)
        {
            Words.Tell(p, "Ascension.Bastions.Cooldown", Color.Orange);
            return;
        }

        _retrofitCooldown = RetrofitCooldownTicks;

        if (!BastionPlacement.TryRetrofitOldWorld(value, out BastionPlacementResult placed, out string failKey))
        {
            Words.Tell(p, failKey, Color.OrangeRed, SiteDisplayName(value));
            return;
        }

        BastionMap.RegisterSite(
            placed.SiteId,
            placed.SiteFeet,
            placed.Bounds,
            placed.SkyVariant,
            placed.PostFeet);

        if (Main.netMode == NetmodeID.Server)
        {
            BroadcastMap();
            EnqueueChangedTilesSync(placed.DirtySyncRects);
        }

        string placedKey = placed.SkyVariant
            ? "Ascension.Bastions.PlacedSky"
            : value is 3 or 4
                ? "Ascension.Bastions.PlacedUnderground"
                : "Ascension.Bastions.PlacedGround";

        Words.Announce(placedKey, Color.Gold, SiteDisplayName(value));
    }

    public override string Status(Player p, int value)
    {
        if ((uint)value < BastionMap.SiteCount)
        {
            string name = SiteDisplayName(value);
            if (!BastionMap.HasSite(value))
                return Words.Text("Ascension.Bastions.StatusAbsent", name);
            return BastionMap.IsSkyVariant(value)
                ? Words.Text("Ascension.Bastions.StatusPresentSky", name)
                : Words.Text("Ascension.Bastions.StatusPresent", name);
        }

        return Words.Text("Ascension.Bastions.StatusSummary", BastionMap.PlacedSiteCount, BastionMap.SiteCount,
            BastionMap.PlacedPostCount, BastionMap.PostCount);
    }

    // =========================================================================
    // SAFE INCREMENTAL SYNC OF CHANGED TILES ONLY
    // =========================================================================

    private void EnqueueChangedTilesSync(List<Rectangle> dirtyRects)
    {
        if (Main.netMode != NetmodeID.Server || dirtyRects == null || dirtyRects.Count == 0)
            return;

        int sentNow = 0;
        for (int i = 0; i < dirtyRects.Count; i++)
        {
            Rectangle rect = dirtyRects[i];
            if (rect.Width <= 0 || rect.Height <= 0)
                continue;

            if (sentNow < ImmediateSyncChunks)
            {
                SendClampedTileRect(rect);
                sentNow++;
            }
            else
            {
                _dirtySyncQueue.Enqueue(rect);
            }
        }
    }

    public override void PostUpdateWorld()
    {
        base.PostUpdateWorld();

        if (_retrofitCooldown > 0)
            _retrofitCooldown--;

        if (Main.netMode != NetmodeID.Server || _dirtySyncQueue.Count == 0)
            return;

        int budget = SyncChunksPerTick;
        while (budget-- > 0 && _dirtySyncQueue.Count > 0)
            SendClampedTileRect(_dirtySyncQueue.Dequeue());
    }

    private static void SendClampedTileRect(Rectangle rect)
    {
        int x = Math.Clamp(rect.X, 1, Main.maxTilesX - 2);
        int y = Math.Clamp(rect.Y, 1, Main.maxTilesY - 2);
        int w = Math.Clamp(rect.Width, 1, Math.Min(16, Main.maxTilesX - 1 - x));
        int h = Math.Clamp(rect.Height, 1, Math.Min(16, Main.maxTilesY - 1 - y));
        NetMessage.SendTileSquare(-1, x, y, w, h);
    }

    private static string SiteDisplayName(int siteId) => Words.Text($"Ascension.Bastions.Site{siteId}");
}
