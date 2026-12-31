using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Common.Ascension;

public enum ApothecaryTrack : byte
{
    Gene = 0,
    Melee = 1,
    Implant = 2,
    Psy = 3
}

public enum ApothecaryLab : byte
{
    Either = 0,  // Chapel (site 1) or Factory (site 2) or ImperialForge + matching bench
    Factory = 1, // Factory / Works (site 2) or ImperialForge + Tinkerer/MythrilAnvil/HeavyWorkBench
    Chapel = 2   // Chapel / Cathedral (site 1) or ImperialForge + CrystalBall/AlchemyTable/Bookcases
}

public enum ApothecaryAction : byte
{
    StatusReport = 0,
    UpgradeTrack = 1,
    SetMode = 2,
    CycleMode = 3,
    SelectActiveSkill = 4,
    CastSkill = 10,
    StartAwakening = 20,
    RitualPulse = 21,
    AbortAwakening = 22,
    ToggleConsole = 30,
    SyncRestore = 99
}

internal enum ApothecaryNetOp : byte
{
    SyncPlayer = 1,
    AuthorizedShot = 2,
    SkillCue = 3,
    AwakeningState = 4,
    ToggleConsole = 5,
    AwakeningCue = 6
}

public readonly struct ApothecaryCost
{
    public readonly int ItemType;
    public readonly int Stack;

    public ApothecaryCost(int itemType, int stack)
    {
        ItemType = itemType;
        Stack = stack;
    }
}

public static class ApothecaryCatalog
{
    public const int ChannelId = 7;
    public const int TrackCount = 4;
    public const int MaxTier = 3;
    public const int AwakeningBit = 21;

    // Cooldowns in ticks (60 ticks = 1 second)
    public const int GeneSkillCooldown = 28 * 60;
    public const int MeleeSkillCooldown = 14 * 60;
    public const int ImplantSkillCooldown = 22 * 60;
    public const int PsySkillCooldown = 12 * 60;
    public const int PsySkillManaCost = 30;
    public const int FurnaceCooldownTicks = 75 * 60;

    // 2x2 art-direction palette: limited, high-contrast, dark-outlined accents
    public static readonly Color GeneTint = new(218, 76, 86);
    public static readonly Color MeleeTint = new(242, 176, 66);
    public static readonly Color ImplantTint = new(96, 214, 232);
    public static readonly Color PsyTint = new(186, 128, 255);
    public static readonly Color InkDark = new(14, 14, 24);
    public static readonly Color GoldHot = new(255, 224, 124);

    public static Color TrackColor(ApothecaryTrack track) => track switch
    {
        ApothecaryTrack.Gene => GeneTint,
        ApothecaryTrack.Melee => MeleeTint,
        ApothecaryTrack.Implant => ImplantTint,
        _ => PsyTint
    };

    public static int MaxMode(ApothecaryTrack track) => track == ApothecaryTrack.Psy ? 3 : 2;

    public static ApothecaryLab RequiredLab(ApothecaryTrack track) => track switch
    {
        ApothecaryTrack.Gene => ApothecaryLab.Either,
        ApothecaryTrack.Melee => ApothecaryLab.Either,
        ApothecaryTrack.Implant => ApothecaryLab.Factory,
        _ => ApothecaryLab.Chapel
    };

    public static int SkillCooldown(ApothecaryTrack track) => track switch
    {
        ApothecaryTrack.Gene => GeneSkillCooldown,
        ApothecaryTrack.Melee => MeleeSkillCooldown,
        ApothecaryTrack.Implant => ImplantSkillCooldown,
        _ => PsySkillCooldown
    };

    public static string TrackKey(ApothecaryTrack track) => track switch
    {
        ApothecaryTrack.Gene => "Gene",
        ApothecaryTrack.Melee => "Melee",
        ApothecaryTrack.Implant => "Implant",
        _ => "Psy"
    };

    public static string TrackName(ApothecaryTrack track) =>
        Words.Text("Ascension.Apothecary.Track." + TrackKey(track));

    public static string ModeName(ApothecaryTrack track, int mode)
    {
        if (mode <= 0)
            return Words.Text("Ascension.Apothecary.Mode.Off");
        int clamped = Math.Clamp(mode, 1, MaxMode(track));
        return Words.Text($"Ascension.Apothecary.Mode.{TrackKey(track)}{clamped}");
    }

    public static string LabName(ApothecaryLab lab) => lab switch
    {
        ApothecaryLab.Factory => Words.Text("Ascension.Apothecary.Lab.Factory"),
        ApothecaryLab.Chapel => Words.Text("Ascension.Apothecary.Lab.Chapel"),
        _ => Words.Text("Ascension.Apothecary.Lab.Either")
    };

    public static ApothecaryCost[] AwakeningOffering() =>
    [
        new ApothecaryCost(ModContent.ItemType<WarpEssence>(), 6),
        new ApothecaryCost(ItemID.FallenStar, 3)
    ];

    public static ApothecaryCost[] UpgradeCost(ApothecaryTrack track, int nextTier)
    {
        int ceramite = ModContent.ItemType<CeramiteBar>();
        int scrap = ModContent.ItemType<CeramiteScrap>();
        int chitin = ModContent.ItemType<TyranidChitin>();
        int necro = ModContent.ItemType<NecrodermisShard>();
        int warp = ModContent.ItemType<WarpEssence>();
        int synapse = ModContent.ItemType<HiveSynapse>();
        int sigil = ModContent.ItemType<DynastySigil>();
        int seal = ModContent.ItemType<RiftSeal>();
        int rage = ModContent.ItemType<RageCog>();
        int blight = ModContent.ItemType<BlightCell>();
        int rune = ModContent.ItemType<RunePlate>();
        int resonator = ModContent.ItemType<Resonator>();
        int blood = ModContent.ItemType<BloodEmber>();
        int rot = ModContent.ItemType<RotHeart>();
        int prism = ModContent.ItemType<PrismEye>();
        int discord = ModContent.ItemType<DiscordPearl>();
        int fang = ModContent.ItemType<TyrantFang>();
        int crown = ModContent.ItemType<CrownShard>();

        return (track, nextTier) switch
        {
            // Heavy Gene Therapy
            (ApothecaryTrack.Gene, 1) =>
            [
                new(ceramite, 5),
                new(chitin, 6),
                new(ItemID.HealingPotion, 5)
            ],
            (ApothecaryTrack.Gene, 2) =>
            [
                new(ceramite, 10),
                new(synapse, 2),
                new(chitin, 12),
                new(ItemID.GreaterHealingPotion, 5)
            ],
            (ApothecaryTrack.Gene, 3) =>
            [
                new(ceramite, 16),
                new(rot, 1),
                new(fang, 1),
                new(blight, 2)
            ],

            // Melee Action Augments
            (ApothecaryTrack.Melee, 1) =>
            [
                new(ceramite, 5),
                new(scrap, 8),
                new(ItemID.FallenStar, 4)
            ],
            (ApothecaryTrack.Melee, 2) =>
            [
                new(ceramite, 10),
                new(rage, 2),
                new(synapse, 1),
                new(ItemID.HellstoneBar, 8)
            ],
            (ApothecaryTrack.Melee, 3) =>
            [
                new(ceramite, 16),
                new(blood, 1),
                new(discord, 1),
                new(rage, 3)
            ],

            // Mechanical Pilot Implants
            (ApothecaryTrack.Implant, 1) =>
            [
                new(ceramite, 6),
                new(necro, 6),
                new(ItemID.Wire, 25)
            ],
            (ApothecaryTrack.Implant, 2) =>
            [
                new(ceramite, 12),
                new(sigil, 2),
                new(necro, 12),
                new(ItemID.Cog, 20)
            ],
            (ApothecaryTrack.Implant, 3) =>
            [
                new(ceramite, 18),
                new(crown, 1),
                new(sigil, 3),
                new(necro, 18)
            ],

            // Psychic Discipline (Tier 1 granted free by Awakening Event, or attunable once Bit 21 is won)
            (ApothecaryTrack.Psy, 1) =>
            [
                new(warp, 8),
                new(seal, 1),
                new(ItemID.FallenStar, 5)
            ],
            (ApothecaryTrack.Psy, 2) =>
            [
                new(warp, 16),
                new(rune, 2),
                new(resonator, 2),
                new(seal, 2)
            ],
            (ApothecaryTrack.Psy, 3) =>
            [
                new(warp, 24),
                new(prism, 1),
                new(seal, 3),
                new(rune, 3),
                new(resonator, 3)
            ],

            _ => Array.Empty<ApothecaryCost>()
        };
    }

    public static string FormatCostList(ApothecaryCost[] costs, Player p = null)
    {
        if (costs == null || costs.Length == 0)
            return "";
        string[] parts = new string[costs.Length];
        for (int i = 0; i < costs.Length; i++)
        {
            string itemName = Lang.GetItemNameValue(costs[i].ItemType);
            if (p != null)
            {
                int have = CountInInventory(p, costs[i].ItemType);
                parts[i] = $"{itemName} {have}/{costs[i].Stack}";
            }
            else
            {
                parts[i] = $"{itemName} x{costs[i].Stack}";
            }
        }
        return string.Join(", ", parts);
    }

    public static int CountInInventory(Player p, int itemType)
    {
        if (p?.inventory == null || itemType <= 0)
            return 0;
        int total = 0;
        int limit = Math.Min(58, p.inventory.Length);
        for (int i = 0; i < limit; i++)
        {
            Item item = p.inventory[i];
            if (item != null && !item.IsAir && item.type == itemType && item.stack > 0)
                total += item.stack;
        }
        return total;
    }

    public static bool HasAllMaterials(Player p, ApothecaryCost[] costs)
    {
        if (p == null || costs == null)
            return false;
        for (int i = 0; i < costs.Length; i++)
        {
            if (CountInInventory(p, costs[i].ItemType) < costs[i].Stack)
                return false;
        }
        return true;
    }

    /// <summary>
    /// Atomically verifies and consumes real materials on SP/Server, syncing modified slots in MP.
    /// </summary>
    public static bool TryConsumeMaterials(Player p, ApothecaryCost[] costs)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !HasAllMaterials(p, costs))
            return false;

        int limit = Math.Min(58, p.inventory.Length);
        for (int c = 0; c < costs.Length; c++)
        {
            int remaining = costs[c].Stack;
            int targetType = costs[c].ItemType;
            for (int i = 0; i < limit && remaining > 0; i++)
            {
                Item item = p.inventory[i];
                if (item == null || item.IsAir || item.type != targetType || item.stack <= 0)
                    continue;
                int take = Math.Min(remaining, item.stack);
                item.stack -= take;
                remaining -= take;
                if (item.stack <= 0)
                    item.TurnToAir();
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, p.whoAmI, i, item.prefix);
            }
        }
        return true;
    }

    /// <summary>
    /// Smart lab check: satisfies via world landmarks (Cathedral/Chapel site 1 or Works/Factory site 2)
    /// OR a bounded O(1) 15x15 tile scan around the player for an Imperial Forge + thematic lab station
    /// so both new Ascension worlds and existing legacy worlds have clear, authentic lab progression.
    /// </summary>
    public static bool HasLabAccess(Player p, ApothecaryLab lab, out bool atLandmark)
    {
        atLandmark = false;
        if (p == null || !p.active)
            return false;

        bool nearChapel = Conquest.Near(p, 1, 1350f);
        bool nearFactory = Conquest.Near(p, 2, 1350f);

        if (lab == ApothecaryLab.Chapel && nearChapel)
        {
            atLandmark = true;
            return true;
        }
        if (lab == ApothecaryLab.Factory && nearFactory)
        {
            atLandmark = true;
            return true;
        }
        if (lab == ApothecaryLab.Either && (nearChapel || nearFactory))
        {
            atLandmark = true;
            return true;
        }

        // Bounded 15x15 scan (only invoked on interaction or throttled client UI refresh).
        int cx = (int)(p.Center.X / 16f);
        int cy = (int)(p.Center.Y / 16f);
        int forgeType = ModContent.TileType<ImperialForge>();
        bool hasForge = false;
        bool hasFactoryBench = false;
        bool hasChapelBench = false;

        int minX = Math.Max(2, cx - 7);
        int maxX = Math.Min(Main.maxTilesX - 3, cx + 7);
        int minY = Math.Max(2, cy - 7);
        int maxY = Math.Min(Main.maxTilesY - 3, cy + 7);

        for (int x = minX; x <= maxX; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                Tile t = Main.tile[x, y];
                if (!t.HasUnactuatedTile)
                    continue;
                int type = t.TileType;
                if (type == forgeType)
                    hasForge = true;
                else if (type is TileID.TinkerersWorkbench or TileID.Anvils or TileID.MythrilAnvil or TileID.HeavyWorkBench)
                    hasFactoryBench = true;
                else if (type is TileID.AlchemyTable or TileID.Bottles or TileID.CrystalBall or TileID.Bookcases)
                    hasChapelBench = true;
            }
        }

        if (!hasForge)
            return false;

        return lab switch
        {
            ApothecaryLab.Factory => hasFactoryBench,
            ApothecaryLab.Chapel => hasChapelBench,
            _ => hasFactoryBench || hasChapelBench
        };
    }

    public static string LabHintForPlayer(Player p)
    {
        if (p == null || !p.active)
            return Words.Text("Ascension.Apothecary.Lab.None");
        bool factory = HasLabAccess(p, ApothecaryLab.Factory, out bool fLand);
        bool chapel = HasLabAccess(p, ApothecaryLab.Chapel, out bool cLand);
        if (factory && chapel)
            return Words.Text("Ascension.Apothecary.Lab.BothReady");
        if (factory)
            return Words.Text(fLand ? "Ascension.Apothecary.Lab.AtFactory" : "Ascension.Apothecary.Lab.FieldFactory");
        if (chapel)
            return Words.Text(cLand ? "Ascension.Apothecary.Lab.AtChapel" : "Ascension.Apothecary.Lab.FieldChapel");
        return Words.Text("Ascension.Apothecary.Lab.None");
    }

    /// <summary>
    /// Packs all 4 tiers (0..3) and all 4 active modes (0..3) into a 16-bit integer (0..65535)
    /// compatible with Conquest.Send(7, action, value).
    /// </summary>
    public static int PackState(ReadOnlySpan<byte> tiers, ReadOnlySpan<byte> modes)
    {
        int packed = 0;
        for (int i = 0; i < TrackCount; i++)
        {
            int t = Math.Clamp((int)tiers[i], 0, MaxTier);
            int m = t == 0 ? 0 : Math.Clamp((int)modes[i], 0, MaxMode((ApothecaryTrack)i));
            packed |= (t & 0x3) << (i * 2);
            packed |= (m & 0x3) << (8 + i * 2);
        }
        return packed & 0xFFFF;
    }

    public static void UnpackState(int packed, Span<byte> tiers, Span<byte> modes)
    {
        int val = packed & 0xFFFF;
        for (int i = 0; i < TrackCount; i++)
        {
            byte t = (byte)Math.Clamp((val >> (i * 2)) & 0x3, 0, MaxTier);
            byte m = (byte)Math.Clamp((val >> (8 + i * 2)) & 0x3, 0, MaxMode((ApothecaryTrack)i));
            if (t == 0)
                m = 0;
            tiers[i] = t;
            modes[i] = m;
        }
    }
}
