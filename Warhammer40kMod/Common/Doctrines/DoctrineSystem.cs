using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Warhammer40kMod.Common.Doctrines;

public sealed class DoctrineSystem : ModSystem
{
    internal sealed class ServerSessionRecord
    {
        public LegionId SelectedLegion = LegionId.Ultramarines;
        public bool HasSelected;
        public uint UnlockedMask = LegionCatalog.StarterMask;
        public int CooldownTicks;
        public long CooldownStampTick;
        public readonly int[] MasteryXp = new int[LegionCatalog.Count];
    }

    private const int MaxCachedRecords = 256;
    private static readonly Dictionary<string, ServerSessionRecord> ServerRecords = new(StringComparer.Ordinal);

    internal static ModKeybind ArtKey { get; private set; }
    internal static ModKeybind CodexKey { get; private set; }

    internal const string ArtKeyName = "Warhammer40kMod/LegionArt";
    internal const string CodexKeyName = "Warhammer40kMod/LegionCodex";

    internal static string ArtKeyLabel => UI.KeyLabels.Format(ArtKeyName, "G");
    internal static string CodexKeyLabel => UI.KeyLabels.Format(CodexKeyName, "K");

    public override void Load()
    {
        ArtKey = KeybindLoader.RegisterKeybind(Mod, "LegionArt", "G");
        CodexKey = KeybindLoader.RegisterKeybind(Mod, "LegionCodex", "K");
        ServerRecords.Clear();
    }

    public override void Unload()
    {
        ArtKey = null;
        CodexKey = null;
        ServerRecords.Clear();
    }

    public override void ClearWorld()
    {
        ServerRecords.Clear();
    }

    internal static bool TryGetServerRecord(string playerName, out ServerSessionRecord record)
    {
        record = null;
        if (Main.netMode != NetmodeID.Server || string.IsNullOrWhiteSpace(playerName))
            return false;
        return ServerRecords.TryGetValue(playerName, out record);
    }

    internal static void SaveServerRecord(DoctrinePlayer dp)
    {
        if (Main.netMode != NetmodeID.Server || dp?.Player == null || string.IsNullOrWhiteSpace(dp.Player.name))
            return;

        string key = dp.Player.name;
        if (!ServerRecords.TryGetValue(key, out ServerSessionRecord record))
        {
            if (ServerRecords.Count >= MaxCachedRecords)
                return;
            record = new ServerSessionRecord();
            ServerRecords[key] = record;
        }

        record.UnlockedMask = (record.UnlockedMask | (dp.UnlockedMask & LegionCatalog.AllMask)) | LegionCatalog.StarterMask;
        if (dp.IsPermanentlyUnlocked(dp.SelectedLegion))
        {
            record.SelectedLegion = dp.SelectedLegion;
            record.HasSelected = true;
        }
        record.CooldownTicks = Math.Clamp(dp.CooldownTicks, 0, 6000);
        record.CooldownStampTick = Main.GameUpdateCount;
        for (int i = 0; i < LegionCatalog.Count; i++)
            record.MasteryXp[i] = Math.Max(record.MasteryXp[i], dp.GetXp((LegionId)i));
    }
}
