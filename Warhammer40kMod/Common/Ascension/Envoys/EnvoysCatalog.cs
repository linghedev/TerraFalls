using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Ammo;
using Warhammer40kMod.Content.Items.Armor;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Items.Relics;
using Warhammer40kMod.Content.Items.Support;
using Warhammer40kMod.Content.Items.Weapons;
using Warhammer40kMod.Content.Trophies;

namespace Warhammer40kMod.Common.Ascension;

public enum EnvoysMissionKind : byte
{
    ShowAllItems,
    ShowAnyItem,
    WearSuited,
    WearScout,
    DeliverSupplies,
    ZoneRecon,
    DualSiteRecon,
    FieldSignal,
    DualFieldSignal,
    FieldHunt,
    PriorWar,
    PriorWarSuited
}

public enum EnvoysChassis : byte
{
    Astartes,
    Cataphract,
    Scout,
    Custodes,
    Guard,
    Sister,
    Mechanist,
    WarpHerald,
    XenosBio,
    XenosTomb,
    XenosOrk,
    XenosTau
}

public enum EnvoysHelmStyle : byte
{
    Hood,
    Plume,
    Topknot,
    WolfPelt,
    Laurel,
    BatWings,
    JaggedHorns,
    HornedCowl,
    PharaohCrest,
    KnightVisor,
    CranialSensor,
    SharkCrest,
    FlakCap,
    TallCrest,
    BobVeil,
    BioCrest,
    NecronCrown,
    OrkJaw,
    TauSensor
}

public enum EnvoysBackStyle : byte
{
    PowerPack,
    Cloak,
    PeltCloak,
    JumpWings,
    ShadowWings,
    IronHalo,
    BrazierHalo,
    Banner,
    ServoArm,
    SporeChimney,
    OrbitingOrb,
    OrbitingTome,
    OrbitingDrone,
    BossPole,
    WarpAura
}

public enum EnvoysGearStyle : byte
{
    PlasmaRifle,
    StormGlaive,
    FrostAxe,
    ChainAxe,
    TowerShield,
    PowerBlade,
    ForgeHammer,
    Bolter,
    LongRifle,
    TwinClaws,
    SonicCannon,
    PlagueCenser,
    WarpStaff,
    Crozius,
    FlamerBrazier,
    DataStaff,
    TitanBaton,
    BioClaws,
    ScrapShoota,
    PulseCarbine
}

public enum EnvoysIdleStyle : byte
{
    Stoic,
    WindSway,
    BreatheHeavy,
    Brace,
    HoverPulse,
    ServoClick,
    SaluteReady,
    EmberPulse,
    ShadowShift,
    HarmonicSway,
    StalkCrouch,
    CenserSwing,
    FloatHover
}

internal readonly struct EnvoysPalette
{
    public readonly Color Dark;
    public readonly Color Mid;
    public readonly Color Bright;
    public readonly Color Trim;
    public readonly Color Accent;

    public EnvoysPalette(Color primary, Color trim, Color accent)
    {
        Dark = Color.Lerp(primary, new Color(16, 16, 24), 0.42f);
        Mid = primary;
        Bright = Color.Lerp(primary, Color.White, 0.28f);
        Trim = trim;
        Accent = accent;
    }
}

internal readonly struct EnvoysSlotDelta
{
    public readonly byte Slot;
    public readonly int ItemType;
    public readonly int Taken;

    public EnvoysSlotDelta(byte slot, int itemType, int taken)
    {
        Slot = slot;
        ItemType = itemType;
        Taken = taken;
    }
}

internal sealed class EnvoysSpec
{
    public readonly int Faction;
    public readonly EnvoysMissionKind Kind;
    public readonly byte TargetCount;
    public readonly EnvoysChassis Chassis;
    public readonly EnvoysHelmStyle Helm;
    public readonly EnvoysBackStyle Back;
    public readonly EnvoysGearStyle Gear;
    public readonly EnvoysIdleStyle Idle;

    public EnvoysSpec(
        int faction,
        EnvoysMissionKind kind,
        byte targetCount,
        EnvoysChassis chassis,
        EnvoysHelmStyle helm,
        EnvoysBackStyle back,
        EnvoysGearStyle gear,
        EnvoysIdleStyle idle)
    {
        Faction = faction;
        Kind = kind;
        TargetCount = targetCount;
        Chassis = chassis;
        Helm = helm;
        Back = back;
        Gear = gear;
        Idle = idle;
    }
}

internal static class EnvoysCatalog
{
    public const int Count = Conquest.Factions;

    private static readonly (Color Primary, Color Trim, Color Accent)[] ExtraPalettes =
    [
        // 24: Imperial Guard — olive flak, khaki web-gear, warm amber las-optic
        (new Color(86, 106, 74), new Color(192, 174, 124), new Color(255, 198, 92)),
        // 25: Golden Guardians — auramite gold, crimson plume/cloak, cyan blade arc
        (new Color(214, 170, 58), new Color(176, 36, 44), new Color(118, 238, 255)),
        // 26: Battle Sisters — obsidian plate, crimson vestments, white-gold flame
        (new Color(42, 40, 50), new Color(178, 34, 48), new Color(255, 184, 78)),
        // 27: Mechanists — martian crimson robes, tarnished brass, phosphor cyan
        (new Color(156, 40, 44), new Color(188, 150, 82), new Color(98, 240, 212)),
        // 28: Titans & Knights — forged steel, royal gold & hazard trim, plasma amber
        (new Color(92, 102, 118), new Color(224, 180, 62), new Color(255, 152, 68)),
        // 29: Chaos Daemons — abyssal crimson-violet, brass sigils, warp magenta
        (new Color(116, 28, 86), new Color(186, 134, 58), new Color(255, 96, 218)),
        // 30: Hive Brood — bone-violet carapace, chitin shadow, bio-magenta
        (new Color(118, 72, 138), new Color(218, 196, 158), new Color(255, 118, 192)),
        // 31: Tomb Dynasty — weathered obsidian-silver, bronze crown, gauss emerald
        (new Color(62, 74, 76), new Color(172, 146, 84), new Color(92, 255, 144)),
        // 32: Scrap Raiders — feral green hide, rust-iron armor, fiery orange spark
        (new Color(78, 128, 56), new Color(168, 96, 52), new Color(255, 168, 58)),
        // 33: Azure Vanguard — ceramic cobalt-azure, clean white trim, orange markerlight
        (new Color(52, 126, 188), new Color(226, 232, 240), new Color(255, 142, 62))
    ];

    public static readonly EnvoysSpec[] All =
    [
        new(0,  EnvoysMissionKind.ShowAllItems,    1, EnvoysChassis.Astartes,   EnvoysHelmStyle.Hood,          EnvoysBackStyle.Cloak,         EnvoysGearStyle.PlasmaRifle,   EnvoysIdleStyle.Stoic),
        new(1,  EnvoysMissionKind.ZoneRecon,       1, EnvoysChassis.Scout,      EnvoysHelmStyle.Plume,         EnvoysBackStyle.Cloak,         EnvoysGearStyle.StormGlaive,   EnvoysIdleStyle.WindSway),
        new(2,  EnvoysMissionKind.FieldHunt,       5, EnvoysChassis.Astartes,   EnvoysHelmStyle.WolfPelt,      EnvoysBackStyle.PeltCloak,     EnvoysGearStyle.FrostAxe,      EnvoysIdleStyle.BreatheHeavy),
        new(3,  EnvoysMissionKind.WearSuited,      1, EnvoysChassis.Cataphract, EnvoysHelmStyle.Laurel,        EnvoysBackStyle.IronHalo,      EnvoysGearStyle.TowerShield,   EnvoysIdleStyle.Brace),
        new(4,  EnvoysMissionKind.DualSiteRecon,   3, EnvoysChassis.Astartes,   EnvoysHelmStyle.Laurel,        EnvoysBackStyle.JumpWings,     EnvoysGearStyle.PowerBlade,    EnvoysIdleStyle.HoverPulse),
        new(5,  EnvoysMissionKind.DeliverSupplies, 1, EnvoysChassis.Cataphract, EnvoysHelmStyle.CranialSensor, EnvoysBackStyle.ServoArm,      EnvoysGearStyle.ForgeHammer,   EnvoysIdleStyle.ServoClick),
        new(6,  EnvoysMissionKind.ShowAllItems,    1, EnvoysChassis.Astartes,   EnvoysHelmStyle.Plume,         EnvoysBackStyle.Banner,        EnvoysGearStyle.Bolter,        EnvoysIdleStyle.SaluteReady),
        new(7,  EnvoysMissionKind.ZoneRecon,       1, EnvoysChassis.Cataphract, EnvoysHelmStyle.Laurel,        EnvoysBackStyle.BrazierHalo,   EnvoysGearStyle.ForgeHammer,   EnvoysIdleStyle.EmberPulse),
        new(8,  EnvoysMissionKind.WearScout,       1, EnvoysChassis.Scout,      EnvoysHelmStyle.Hood,          EnvoysBackStyle.ShadowWings,   EnvoysGearStyle.TwinClaws,     EnvoysIdleStyle.ShadowShift),
        new(9,  EnvoysMissionKind.PriorWar,        1, EnvoysChassis.Astartes,   EnvoysHelmStyle.Plume,         EnvoysBackStyle.Cloak,         EnvoysGearStyle.SonicCannon,   EnvoysIdleStyle.HarmonicSway),
        new(10, EnvoysMissionKind.DeliverSupplies, 1, EnvoysChassis.Cataphract, EnvoysHelmStyle.CranialSensor, EnvoysBackStyle.ServoArm,      EnvoysGearStyle.ForgeHammer,   EnvoysIdleStyle.Brace),
        new(11, EnvoysMissionKind.FieldHunt,       8, EnvoysChassis.Scout,      EnvoysHelmStyle.BatWings,      EnvoysBackStyle.ShadowWings,   EnvoysGearStyle.TwinClaws,     EnvoysIdleStyle.StalkCrouch),
        new(12, EnvoysMissionKind.FieldHunt,       8, EnvoysChassis.Astartes,   EnvoysHelmStyle.JaggedHorns,   EnvoysBackStyle.PowerPack,     EnvoysGearStyle.ChainAxe,      EnvoysIdleStyle.BreatheHeavy),
        new(13, EnvoysMissionKind.PriorWar,        1, EnvoysChassis.Cataphract, EnvoysHelmStyle.HornedCowl,    EnvoysBackStyle.SporeChimney,  EnvoysGearStyle.PlagueCenser,  EnvoysIdleStyle.CenserSwing),
        new(14, EnvoysMissionKind.FieldSignal,     1, EnvoysChassis.Astartes,   EnvoysHelmStyle.PharaohCrest,  EnvoysBackStyle.OrbitingOrb,   EnvoysGearStyle.WarpStaff,     EnvoysIdleStyle.FloatHover),
        new(15, EnvoysMissionKind.PriorWar,        1, EnvoysChassis.Cataphract, EnvoysHelmStyle.Topknot,       EnvoysBackStyle.PeltCloak,     EnvoysGearStyle.TwinClaws,     EnvoysIdleStyle.SaluteReady),
        new(16, EnvoysMissionKind.FieldSignal,     1, EnvoysChassis.Astartes,   EnvoysHelmStyle.Hood,          EnvoysBackStyle.BrazierHalo,   EnvoysGearStyle.Crozius,       EnvoysIdleStyle.EmberPulse),
        new(17, EnvoysMissionKind.FieldSignal,     1, EnvoysChassis.Scout,      EnvoysHelmStyle.KnightVisor,   EnvoysBackStyle.Cloak,         EnvoysGearStyle.LongRifle,     EnvoysIdleStyle.ShadowShift),
        new(18, EnvoysMissionKind.ShowAnyItem,     1, EnvoysChassis.Astartes,   EnvoysHelmStyle.KnightVisor,   EnvoysBackStyle.Banner,        EnvoysGearStyle.TowerShield,   EnvoysIdleStyle.Stoic),
        new(19, EnvoysMissionKind.FieldHunt,       6, EnvoysChassis.Cataphract, EnvoysHelmStyle.KnightVisor,   EnvoysBackStyle.IronHalo,      EnvoysGearStyle.StormGlaive,   EnvoysIdleStyle.HoverPulse),
        new(20, EnvoysMissionKind.FieldHunt,       8, EnvoysChassis.Astartes,   EnvoysHelmStyle.KnightVisor,   EnvoysBackStyle.PowerPack,     EnvoysGearStyle.LongRifle,     EnvoysIdleStyle.SaluteReady),
        new(21, EnvoysMissionKind.PriorWar,        1, EnvoysChassis.Cataphract, EnvoysHelmStyle.Topknot,       EnvoysBackStyle.WarpAura,      EnvoysGearStyle.TwinClaws,     EnvoysIdleStyle.Brace),
        new(22, EnvoysMissionKind.DualSiteRecon,   3, EnvoysChassis.Astartes,   EnvoysHelmStyle.Hood,          EnvoysBackStyle.OrbitingTome,  EnvoysGearStyle.WarpStaff,     EnvoysIdleStyle.HarmonicSway),
        new(23, EnvoysMissionKind.ZoneRecon,       1, EnvoysChassis.Astartes,   EnvoysHelmStyle.SharkCrest,    EnvoysBackStyle.PowerPack,     EnvoysGearStyle.ChainAxe,      EnvoysIdleStyle.StalkCrouch),
        new(24, EnvoysMissionKind.DeliverSupplies, 1, EnvoysChassis.Guard,      EnvoysHelmStyle.FlakCap,       EnvoysBackStyle.Cloak,         EnvoysGearStyle.LongRifle,     EnvoysIdleStyle.SaluteReady),
        new(25, EnvoysMissionKind.PriorWarSuited,  1, EnvoysChassis.Custodes,   EnvoysHelmStyle.TallCrest,     EnvoysBackStyle.Cloak,         EnvoysGearStyle.StormGlaive,   EnvoysIdleStyle.Stoic),
        new(26, EnvoysMissionKind.DeliverSupplies, 1, EnvoysChassis.Sister,     EnvoysHelmStyle.BobVeil,       EnvoysBackStyle.BrazierHalo,   EnvoysGearStyle.FlamerBrazier, EnvoysIdleStyle.EmberPulse),
        new(27, EnvoysMissionKind.FieldSignal,     1, EnvoysChassis.Mechanist,  EnvoysHelmStyle.Hood,          EnvoysBackStyle.ServoArm,      EnvoysGearStyle.DataStaff,     EnvoysIdleStyle.ServoClick),
        new(28, EnvoysMissionKind.ShowAnyItem,     1, EnvoysChassis.Cataphract, EnvoysHelmStyle.CranialSensor, EnvoysBackStyle.Banner,        EnvoysGearStyle.TitanBaton,    EnvoysIdleStyle.Brace),
        new(29, EnvoysMissionKind.FieldHunt,       8, EnvoysChassis.WarpHerald, EnvoysHelmStyle.JaggedHorns,   EnvoysBackStyle.WarpAura,      EnvoysGearStyle.WarpStaff,     EnvoysIdleStyle.FloatHover),
        new(30, EnvoysMissionKind.PriorWar,        1, EnvoysChassis.XenosBio,   EnvoysHelmStyle.BioCrest,      EnvoysBackStyle.SporeChimney,  EnvoysGearStyle.BioClaws,      EnvoysIdleStyle.StalkCrouch),
        new(31, EnvoysMissionKind.FieldSignal,     1, EnvoysChassis.XenosTomb,  EnvoysHelmStyle.NecronCrown,   EnvoysBackStyle.OrbitingOrb,   EnvoysGearStyle.StormGlaive,   EnvoysIdleStyle.FloatHover),
        new(32, EnvoysMissionKind.DeliverSupplies, 1, EnvoysChassis.XenosOrk,   EnvoysHelmStyle.OrkJaw,        EnvoysBackStyle.BossPole,      EnvoysGearStyle.ScrapShoota,   EnvoysIdleStyle.BreatheHeavy),
        new(33, EnvoysMissionKind.DualFieldSignal, 3, EnvoysChassis.XenosTau,   EnvoysHelmStyle.TauSensor,     EnvoysBackStyle.OrbitingDrone, EnvoysGearStyle.PulseCarbine,  EnvoysIdleStyle.HoverPulse)
    ];

    public static EnvoysSpec Get(int f) => (uint)f < Count ? All[f] : All[0];

    public static string CharName(int f) => (uint)f < Count ? Words.Text($"Ascension.Envoys.Name.{f:D2}") : "";

    public static string SiteName(int site) => (uint)site < Conquest.Sites ? Words.Text($"Ascension.Envoys.Site.{site}") : "";

    public static EnvoysPalette GetPalette(int f)
    {
        if ((uint)f < 24)
        {
            LegionProfile p = LegionCatalog.Get((LegionId)f);
            return new EnvoysPalette(p.Primary, p.Secondary, p.Accent);
        }
        int extra = Math.Clamp(f - 24, 0, ExtraPalettes.Length - 1);
        var e = ExtraPalettes[extra];
        return new EnvoysPalette(e.Primary, e.Trim, e.Accent);
    }

    // --- Inventory Helpers (Skip favorited items when spending to prevent accidental loss) ---

    public static int CountInventory(Player p, int itemType, bool skipFavorited = false)
    {
        if (p?.inventory == null || itemType <= 0) return 0;
        int total = 0;
        int maxSlot = Math.Min(58, p.inventory.Length);
        for (int i = 0; i < maxSlot; i++)
        {
            Item it = p.inventory[i];
            if (it == null || it.IsAir || it.type != itemType) continue;
            if (skipFavorited && it.favorited) continue;
            total += it.stack;
        }
        return total;
    }

    public static int CountEither(Player p, int typeA, int typeB, bool skipFavorited = false)
        => CountInventory(p, typeA, skipFavorited) + CountInventory(p, typeB, skipFavorited);

    public static bool HasScoutArmorEquipped(Player p)
    {
        if (p?.armor == null || p.armor.Length < 3) return false;
        return p.armor[0].type == ModContent.ItemType<ScoutHelmet>()
            && p.armor[1].type == ModContent.ItemType<ScoutBreastplate>()
            && p.armor[2].type == ModContent.ItemType<ScoutGreaves>();
    }

    public static bool TryConsume(Player p, int itemType, int amount, List<EnvoysSlotDelta> deltas)
    {
        if (CountInventory(p, itemType, skipFavorited: true) < amount) return false;
        int remaining = amount;
        int maxSlot = Math.Min(58, p.inventory.Length);
        for (int i = 0; i < maxSlot && remaining > 0; i++)
        {
            Item it = p.inventory[i];
            if (it == null || it.IsAir || it.favorited || it.type != itemType) continue;
            int take = Math.Min(it.stack, remaining);
            it.stack -= take;
            if (it.stack <= 0) it.TurnToAir();
            remaining -= take;
            deltas.Add(new EnvoysSlotDelta((byte)i, itemType, take));
        }
        return remaining == 0;
    }

    public static bool TryConsumeEither(Player p, int typeA, int typeB, int amount, List<EnvoysSlotDelta> deltas)
    {
        if (CountEither(p, typeA, typeB, skipFavorited: true) < amount) return false;
        int remaining = amount;
        int maxSlot = Math.Min(58, p.inventory.Length);
        for (int pass = 0; pass < 2 && remaining > 0; pass++)
        {
            int targetType = pass == 0 ? typeA : typeB;
            for (int i = 0; i < maxSlot && remaining > 0; i++)
            {
                Item it = p.inventory[i];
                if (it == null || it.IsAir || it.favorited || it.type != targetType) continue;
                int take = Math.Min(it.stack, remaining);
                it.stack -= take;
                if (it.stack <= 0) it.TurnToAir();
                remaining -= take;
                deltas.Add(new EnvoysSlotDelta((byte)i, targetType, take));
            }
        }
        return remaining == 0;
    }

    // --- Mission Evaluation (Pure Read-Only Check) ---

    public static bool IsObjectiveMet(Player p, int f, byte progress, out bool blockedByFavorite)
    {
        blockedByFavorite = false;
        if (p == null || !p.active || (uint)f >= Count) return false;

        switch (f)
        {
            // Category A: Proof of Gear / Wargear Inspection (NEVER consumed)
            case 0: // Dark Angels: PlasmaGun + OverchargeCore
                return CountInventory(p, ModContent.ItemType<PlasmaGun>()) >= 1
                    && CountInventory(p, ModContent.ItemType<OverchargeCore>()) >= 1;

            case 3: // Imperial Fists: Complete Heavy Power Armor
                return Conquest.Suited(p);

            case 6: // Ultramarines: Chainsword + Bolter + 50 BoltRounds (shown, not spent)
                return CountInventory(p, ModContent.ItemType<Chainsword>()) >= 1
                    && CountInventory(p, ModContent.ItemType<Bolter>()) >= 1
                    && CountInventory(p, ModContent.ItemType<BoltRound>()) >= 50;

            case 8: // Raven Guard: Complete Scout Armor equipped
                return HasScoutArmorEquipped(p);

            case 18: // Black Templars: PowerSword OR Eviscerator OR OathGlaive
                return CountInventory(p, ModContent.ItemType<PowerSword>()) >= 1
                    || CountInventory(p, ModContent.ItemType<Eviscerator>()) >= 1
                    || CountInventory(p, ModContent.ItemType<OathGlaive>()) >= 1;

            case 28: // Titans & Knights: DreadnoughtCore OR KnightCore
                return CountInventory(p, ModContent.ItemType<DreadnoughtCore>()) >= 1
                    || CountInventory(p, ModContent.ItemType<KnightCore>()) >= 1;

            // Category B: Exploration / Recon Patrols (tracked in progress)
            case 1:  // White Scars: Sky layer recon
            case 7:  // Salamanders: Underworld recon
            case 23: // Carcharodons: Ocean submersion recon
                return progress >= 1;

            case 4:  // Blood Angels: City + Hive dual patrol
            case 22: // Blood Ravens: Cathedral + Works archive patrol
                return (progress & 3) == 3;

            // Category C: Field Signals (tracked in progress via /tf 2 1 <f> or 2s dwell)
            case 14: // Thousand Sons: Night Cathedral astro-ping
            case 16: // Word Bearers: Cavern litany broadcast
            case 17: // Alpha Legion: City dead-drop ping
            case 27: // Mechanists: Tomb conduit calibration
            case 31: // Tomb Dynasty: Desert or Works phase-node alignment
                return progress >= 1;

            case 33: // Azure Vanguard: Overworld away from Tomb + Hive perimeter uplinks
                return (progress & 3) == 3;

            // Category D: Tactical Field Hunts (tracked in progress via EnvoysKillTracker)
            case 2:  // Space Wolves: 5 Snow kills
            case 11: // Night Lords: 8 Night kills
            case 12: // World Eaters: 8 Close-quarters kills
            case 19: // Grey Knights: 6 Armored Underworld/Dungeon/Night kills
            case 20: // Deathwatch: 8 Jungle/Hive kills
            case 29: // Chaos Daemons: 8 Evil/Underworld/Night-Hive kills
                return progress >= All[f].TargetCount;

            // Category E: Prior Wars & Campaign Proofs (Conquest API, acyclic)
            case 9:  // Emperor's Children: Cathedral Site (17) OR Secrets Arena (4)
                return Conquest.Won(17) || Conquest.Won(4);

            case 13: // Death Guard: Plague Arena (3) OR Hive Site (19) OR Jungle War (14)
                return Conquest.Won(3) || Conquest.Won(19) || Conquest.Won(14);

            case 15: // Sons of Horus: City Site (16) OR Street Rescue (0) OR Street Last Stand (1)
                return Conquest.Won(16) || Conquest.Won(0) || Conquest.Won(1);

            case 21: // Black Legion: 2+ Factions cleared OR any Champion Arena (2..5)
                return Conquest.Count(p) >= 2
                    || Conquest.Won(2) || Conquest.Won(3) || Conquest.Won(4) || Conquest.Won(5);

            case 25: // Golden Guardians: Wearing Heavy Armor + (Street Last Stand (1) OR Awakening (21) OR 3+ Factions)
                return Conquest.Suited(p)
                    && (Conquest.Won(1) || Conquest.Won(21) || Conquest.Count(p) >= 3);

            case 30: // Hive Brood: Hive Site (19) OR Hive Interior (6)
                return Conquest.Won(19) || Conquest.Won(6);

            // Category F: Delivering Supplies (fair stackable spending, skipping favorited)
            case 5: // Iron Hands: 5 CeramiteBar + 10 Wire
                return CheckDelivery(
                    CountInventory(p, ModContent.ItemType<CeramiteBar>(), true) >= 5
                        && CountInventory(p, ItemID.Wire, true) >= 10,
                    CountInventory(p, ModContent.ItemType<CeramiteBar>(), false) >= 5
                        && CountInventory(p, ItemID.Wire, false) >= 10,
                    out blockedByFavorite);

            case 10: // Iron Warriors: 100 BoltRound + 8 Iron/Lead Bar
                return CheckDelivery(
                    CountInventory(p, ModContent.ItemType<BoltRound>(), true) >= 100
                        && CountEither(p, ItemID.IronBar, ItemID.LeadBar, true) >= 8,
                    CountInventory(p, ModContent.ItemType<BoltRound>(), false) >= 100
                        && CountEither(p, ItemID.IronBar, ItemID.LeadBar, false) >= 8,
                    out blockedByFavorite);

            case 24: // Imperial Guard: 50 BoltRound + 5 HealingPotion
                return CheckDelivery(
                    CountInventory(p, ModContent.ItemType<BoltRound>(), true) >= 50
                        && CountInventory(p, ItemID.HealingPotion, true) >= 5,
                    CountInventory(p, ModContent.ItemType<BoltRound>(), false) >= 50
                        && CountInventory(p, ItemID.HealingPotion, false) >= 5,
                    out blockedByFavorite);

            case 26: // Battle Sisters: 4 CeramiteBar + 20 Torch
                return CheckDelivery(
                    CountInventory(p, ModContent.ItemType<CeramiteBar>(), true) >= 4
                        && CountInventory(p, ItemID.Torch, true) >= 20,
                    CountInventory(p, ModContent.ItemType<CeramiteBar>(), false) >= 4
                        && CountInventory(p, ItemID.Torch, false) >= 20,
                    out blockedByFavorite);

            case 32: // Scrap Raiders: 4 (CeramiteBar or CeramiteScrap) + 10 Iron/Lead Bar
                return CheckDelivery(
                    CountEither(p, ModContent.ItemType<CeramiteBar>(), ModContent.ItemType<CeramiteScrap>(), true) >= 4
                        && CountEither(p, ItemID.IronBar, ItemID.LeadBar, true) >= 10,
                    CountEither(p, ModContent.ItemType<CeramiteBar>(), ModContent.ItemType<CeramiteScrap>(), false) >= 4
                        && CountEither(p, ItemID.IronBar, ItemID.LeadBar, false) >= 10,
                    out blockedByFavorite);

            default:
                return false;
        }
    }

    private static bool CheckDelivery(bool unfavOk, bool anyOk, out bool blockedByFavorite)
    {
        blockedByFavorite = !unfavOk && anyOk;
        return unfavOk;
    }

    // Atomically consumes required supplies on server/SP after Advance succeeds.
    // Always returns true for non-delivery missions (zero consumption).
    public static bool SpendSupplies(Player p, int f, List<EnvoysSlotDelta> deltas)
    {
        deltas.Clear();
        return f switch
        {
            5 => TryConsume(p, ModContent.ItemType<CeramiteBar>(), 5, deltas)
                && TryConsume(p, ItemID.Wire, 10, deltas),
            10 => TryConsume(p, ModContent.ItemType<BoltRound>(), 100, deltas)
                && TryConsumeEither(p, ItemID.IronBar, ItemID.LeadBar, 8, deltas),
            24 => TryConsume(p, ModContent.ItemType<BoltRound>(), 50, deltas)
                && TryConsume(p, ItemID.HealingPotion, 5, deltas),
            26 => TryConsume(p, ModContent.ItemType<CeramiteBar>(), 4, deltas)
                && TryConsume(p, ItemID.Torch, 20, deltas),
            32 => TryConsumeEither(p, ModContent.ItemType<CeramiteBar>(), ModContent.ItemType<CeramiteScrap>(), 4, deltas)
                && TryConsumeEither(p, ItemID.IronBar, ItemID.LeadBar, 10, deltas),
            _ => true
        };
    }

    // --- Live Field Condition Helpers (for Server Recon, Auto-Signal & FieldHunt) ---

    public static byte EvaluateReconMask(Player p, int f, byte current)
    {
        return f switch
        {
            1 => p.ZoneSkyHeight ? (byte)1 : current,
            4 => (byte)(current | (Conquest.Near(p, 0) ? 1 : 0) | (Conquest.Near(p, 3) ? 2 : 0)),
            7 => p.ZoneUnderworldHeight ? (byte)1 : current,
            22 => (byte)(current | (Conquest.Near(p, 1) ? 1 : 0) | (Conquest.Near(p, 2) ? 2 : 0)),
            23 => (p.ZoneBeach && p.wet) ? (byte)1 : current,
            _ => current
        };
    }

    public static bool IsSignalMission(int f) => f is 14 or 16 or 17 or 27 or 31 or 33;

    public static byte EvaluateSignalCondition(Player p, int f, byte current)
    {
        return f switch
        {
            14 => (!Main.dayTime && Conquest.Near(p, 1)) ? (byte)1 : current,
            16 => p.ZoneRockLayerHeight ? (byte)1 : current,
            17 => (Conquest.Near(p, 0) && !Conquest.Near(p, 4)) ? (byte)1 : current,
            27 => Conquest.Near(p, 4) ? (byte)1 : current,
            31 => (p.ZoneDesert || p.ZoneUndergroundDesert || Conquest.Near(p, 2)) ? (byte)1 : current,
            33 => (byte)(current
                | ((p.ZoneOverworldHeight && !Conquest.Near(p, 4)) ? 1 : 0)
                | (Conquest.Near(p, 3) ? 2 : 0)),
            _ => current
        };
    }

    public static bool MatchesFieldHunt(Player p, NPC victim, int f)
    {
        return f switch
        {
            2 => p.ZoneSnow,
            11 => !Main.dayTime,
            12 => p.DistanceSQ(victim.Center) <= 260f * 260f,
            19 => p.statDefense >= 20 && (p.ZoneUnderworldHeight || p.ZoneDungeon || !Main.dayTime),
            20 => p.ZoneJungle || Conquest.Near(p, 3),
            29 => p.ZoneCorrupt || p.ZoneCrimson || p.ZoneUnderworldHeight || (!Main.dayTime && Conquest.Near(p, 3)),
            _ => false
        };
    }

    // --- Smart Hint Formatter (Used by Expedition.Status & Chat Guidance) ---

    public static string FormatActiveHint(Player p, int f, byte progress)
    {
        if (IsObjectiveMet(p, f, progress, out bool favBlocked))
        {
            return Words.Text("Ascension.Envoys.Hint.Ready", CharName(f), SiteName(Conquest.Home(f)));
        }
        if (favBlocked)
        {
            return Words.Text("Ascension.Envoys.Hint.Unfavorite");
        }

        string ok = Words.Text("Ascension.Envoys.Mark.Ok");
        string no = Words.Text("Ascension.Envoys.Mark.No");

        return f switch
        {
            0 => Words.Text("Ascension.Envoys.Hint.00",
                Math.Min(1, CountInventory(p, ModContent.ItemType<PlasmaGun>())),
                Math.Min(1, CountInventory(p, ModContent.ItemType<OverchargeCore>()))),
            1 => Words.Text("Ascension.Envoys.Hint.01"),
            2 => Words.Text("Ascension.Envoys.Hint.02", progress, All[2].TargetCount),
            3 => Words.Text("Ascension.Envoys.Hint.03"),
            4 => Words.Text("Ascension.Envoys.Hint.04",
                (progress & 1) != 0 ? ok : no,
                (progress & 2) != 0 ? ok : no),
            5 => Words.Text("Ascension.Envoys.Hint.05",
                Math.Min(5, CountInventory(p, ModContent.ItemType<CeramiteBar>(), true)),
                Math.Min(10, CountInventory(p, ItemID.Wire, true))),
            6 => Words.Text("Ascension.Envoys.Hint.06",
                Math.Min(1, CountInventory(p, ModContent.ItemType<Chainsword>())),
                Math.Min(1, CountInventory(p, ModContent.ItemType<Bolter>())),
                Math.Min(50, CountInventory(p, ModContent.ItemType<BoltRound>()))),
            7 => Words.Text("Ascension.Envoys.Hint.07"),
            8 => Words.Text("Ascension.Envoys.Hint.08"),
            9 => Words.Text("Ascension.Envoys.Hint.09"),
            10 => Words.Text("Ascension.Envoys.Hint.10",
                Math.Min(100, CountInventory(p, ModContent.ItemType<BoltRound>(), true)),
                Math.Min(8, CountEither(p, ItemID.IronBar, ItemID.LeadBar, true))),
            11 => Words.Text("Ascension.Envoys.Hint.11", progress, All[11].TargetCount),
            12 => Words.Text("Ascension.Envoys.Hint.12", progress, All[12].TargetCount),
            13 => Words.Text("Ascension.Envoys.Hint.13"),
            14 => Words.Text("Ascension.Envoys.Hint.14"),
            15 => Words.Text("Ascension.Envoys.Hint.15"),
            16 => Words.Text("Ascension.Envoys.Hint.16"),
            17 => Words.Text("Ascension.Envoys.Hint.17"),
            18 => Words.Text("Ascension.Envoys.Hint.18"),
            19 => Words.Text("Ascension.Envoys.Hint.19", progress, All[19].TargetCount, p.statDefense),
            20 => Words.Text("Ascension.Envoys.Hint.20", progress, All[20].TargetCount),
            21 => Words.Text("Ascension.Envoys.Hint.21", Math.Min(2, Conquest.Count(p))),
            22 => Words.Text("Ascension.Envoys.Hint.22",
                (progress & 1) != 0 ? ok : no,
                (progress & 2) != 0 ? ok : no),
            23 => Words.Text("Ascension.Envoys.Hint.23"),
            24 => Words.Text("Ascension.Envoys.Hint.24",
                Math.Min(50, CountInventory(p, ModContent.ItemType<BoltRound>(), true)),
                Math.Min(5, CountInventory(p, ItemID.HealingPotion, true))),
            25 => Words.Text("Ascension.Envoys.Hint.25",
                Conquest.Suited(p) ? ok : no,
                (Conquest.Won(1) || Conquest.Won(21) || Conquest.Count(p) >= 3) ? ok : no,
                Math.Min(3, Conquest.Count(p))),
            26 => Words.Text("Ascension.Envoys.Hint.26",
                Math.Min(4, CountInventory(p, ModContent.ItemType<CeramiteBar>(), true)),
                Math.Min(20, CountInventory(p, ItemID.Torch, true))),
            27 => Words.Text("Ascension.Envoys.Hint.27"),
            28 => Words.Text("Ascension.Envoys.Hint.28"),
            29 => Words.Text("Ascension.Envoys.Hint.29", progress, All[29].TargetCount),
            30 => Words.Text("Ascension.Envoys.Hint.30"),
            31 => Words.Text("Ascension.Envoys.Hint.31"),
            32 => Words.Text("Ascension.Envoys.Hint.32",
                Math.Min(4, CountEither(p, ModContent.ItemType<CeramiteBar>(), ModContent.ItemType<CeramiteScrap>(), true)),
                Math.Min(10, CountEither(p, ItemID.IronBar, ItemID.LeadBar, true))),
            33 => Words.Text("Ascension.Envoys.Hint.33",
                (progress & 1) != 0 ? ok : no,
                (progress & 2) != 0 ? ok : no),
            _ => ""
        };
    }
}
