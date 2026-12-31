using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Items.Materials;

namespace Warhammer40kMod.Common.Ascension;

public enum ColossusState : byte
{
    Docked = 0,
    Descending = 1,
    Piloted = 2,
    Stationed = 3
}

public enum ColossusSiegePhase : byte
{
    None = 0,
    Charging = 1,
    Firing = 2,
    Venting = 3
}

internal enum ColossusPacketOp : byte
{
    FullState = 1,
    AuthorizedShot = 2,
    WorldVfx = 3
}

internal enum ColossusVfxCue : byte
{
    Touchdown = 1,
    SiegeCharge = 2,
    SiegeFire = 3,
    ThermalVent = 4,
    Withdraw = 5,
    Station = 6,
    WeldPulse = 7,
    StageAdvance = 8,
    Commissioned = 9,
    SentryShot = 10,
    HullImpact = 11
}

internal static class ColossusData
{
    internal const int ChannelId = 8;
    internal const int TitanBuiltBit = 22;
    internal const int FactorySiteId = 2;
    internal const int TotalStages = 4;

    // Channel 8 Action IDs (exposed to parent Atlas, /tf 8 <action> <value>, and local item/HUD).
    internal const int ActionStatus = 0;
    internal const int ActionInvest = 1;
    internal const int ActionFabricate = 2;
    internal const int ActionClaimRelay = 3;
    internal const int ActionDeployOrBoard = 4;
    internal const int ActionStation = 5;
    internal const int ActionWithdraw = 6;
    internal const int ActionFieldRefit = 7;
    internal const int ActionPilotInput = 8;

    // Core mech capacities and timings.
    internal const int MaxHull = 1000;
    internal const int MaxFuel = 1000;
    internal const int MaxCharge = 1000;
    internal const int MaxHeat = 100;
    internal const int DescentDuration = 66;
    internal const int SiegeChargeTicks = 32;
    internal const int SiegeFireTicks = 26;
    internal const int SiegeVentTicks = 18;
    internal const int OverheatLockTicks = 110;
    internal const int PrimaryCooldownTicks = 20;
    internal const int SecondaryCooldownTicks = 210;
    internal const int PrimaryChargeCost = 85;
    internal const int SiegeChargeCost = 420;
    internal const int OverclockHeatThreshold = 60;
    internal const int RefitNormalTicks = 12 * 60;
    internal const int RefitEmergencyTicks = 25 * 60;
    internal const int RefitDisconnectTicks = 15 * 60;
    internal const float BoardRange = 540f;
    internal const float SentryRange = 980f;
    internal const float MaxAimRange = 1280f;
    internal const float FactoryProximity = 1350f;

    // Palette (2x2 pixel-snapped, bold ink outline, 3-value steel/gold/crimson clusters, cyan/amber hot accents).
    internal static readonly Color Ink = new(12, 14, 21);
    internal static readonly Color SteelDark = new(37, 42, 56);
    internal static readonly Color SteelMid = new(68, 78, 100);
    internal static readonly Color SteelLight = new(117, 131, 158);
    internal static readonly Color GoldDark = new(90, 65, 24);
    internal static readonly Color GoldMid = new(166, 125, 50);
    internal static readonly Color GoldBright = new(232, 192, 98);
    internal static readonly Color CrimsonDark = new(77, 28, 34);
    internal static readonly Color CrimsonMid = new(138, 45, 52);
    internal static readonly Color CrimsonLight = new(189, 72, 76);
    internal static readonly Color PlasmaCyan = new(94, 214, 248);
    internal static readonly Color PlasmaCore = new(208, 248, 255);
    internal static readonly Color SiegeAmber = new(255, 178, 66);
    internal static readonly Color SiegeCore = new(255, 242, 188);
    internal static readonly Color HazardYellow = new(234, 184, 52);
    internal static readonly Color GantryDark = new(32, 36, 46);
    internal static readonly Color GantryMid = new(62, 70, 86);
    internal static readonly Color GantryLight = new(104, 114, 132);

    internal readonly struct MaterialCost
    {
        public readonly int ItemType;
        public readonly int AltItemType;
        public readonly int Count;
        public readonly string LabelKey;

        public MaterialCost(int itemType, int count, string labelKey, int altItemType = 0)
        {
            ItemType = itemType;
            AltItemType = altItemType;
            Count = count;
            LabelKey = labelKey;
        }
    }

    internal static MaterialCost[] GetStageCosts(int stage) => stage switch
    {
        0 => new[]
        {
            new MaterialCost(ModContent.ItemType<CeramiteBar>(), 14, "MatCeramite"),
            new MaterialCost(ItemID.IronBar, 20, "MatIron", ItemID.LeadBar),
            new MaterialCost(ItemID.Wire, 30, "MatWire")
        },
        1 => new[]
        {
            new MaterialCost(ModContent.ItemType<CeramiteBar>(), 18, "MatCeramite"),
            new MaterialCost(ModContent.ItemType<NecrodermisShard>(), 10, "MatNecro"),
            new MaterialCost(ItemID.HallowedBar, 12, "MatHallowed"),
            new MaterialCost(ModContent.ItemType<RiftSeal>(), 1, "MatRiftSeal")
        },
        2 => new[]
        {
            new MaterialCost(ModContent.ItemType<CeramiteBar>(), 22, "MatCeramite"),
            new MaterialCost(ModContent.ItemType<TyranidChitin>(), 12, "MatChitin"),
            new MaterialCost(ModContent.ItemType<HiveSynapse>(), 2, "MatSynapse"),
            new MaterialCost(ModContent.ItemType<DynastySigil>(), 2, "MatSigil"),
            new MaterialCost(ItemID.Cog, 30, "MatCog")
        },
        3 => new[]
        {
            new MaterialCost(ModContent.ItemType<CeramiteBar>(), 26, "MatCeramite"),
            new MaterialCost(ModContent.ItemType<WarpEssence>(), 10, "MatWarp"),
            new MaterialCost(ModContent.ItemType<TyrantFang>(), 1, "MatFang"),
            new MaterialCost(ModContent.ItemType<CrownShard>(), 1, "MatCrown"),
            new MaterialCost(ItemID.ChlorophyteBar, 14, "MatChlorophyte")
        },
        _ => Array.Empty<MaterialCost>()
    };

    internal static int GetStageCycleDurationTicks(int stage) => stage switch
    {
        0 => 15 * 60,
        1 => 18 * 60,
        2 => 18 * 60,
        3 => 12 * 60,
        _ => 12 * 60
    };

    internal static bool StageAcceptsCombatProgress(int stage) => stage is 1 or 2;

    internal static int CountOwned(Player p, in MaterialCost cost)
    {
        if (p == null || !p.active) return 0;
        int total = 0;
        for (int i = 0; i < 58; i++)
        {
            Item it = p.inventory[i];
            if (it == null || it.IsAir || it.stack <= 0) continue;
            if (it.type == cost.ItemType || (cost.AltItemType > 0 && it.type == cost.AltItemType))
                total += it.stack;
        }
        return total;
    }

    internal static bool HasAllMaterials(Player p, MaterialCost[] costs)
    {
        for (int i = 0; i < costs.Length; i++)
        {
            if (CountOwned(p, in costs[i]) < costs[i].Count)
                return false;
        }
        return true;
    }

    internal static bool TryConsumeMaterials(Player p, MaterialCost[] costs)
    {
        if (!HasAllMaterials(p, costs))
            return false;

        for (int c = 0; c < costs.Length; c++)
        {
            int remaining = costs[c].Count;
            int mainType = costs[c].ItemType;
            int altType = costs[c].AltItemType;

            for (int i = 0; i < 58 && remaining > 0; i++)
            {
                Item it = p.inventory[i];
                if (it == null || it.IsAir || it.stack <= 0) continue;
                if (it.type != mainType && (altType <= 0 || it.type != altType)) continue;

                int take = Math.Min(remaining, it.stack);
                it.stack -= take;
                remaining -= take;
                if (it.stack <= 0) it.TurnToAir();
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, p.whoAmI, i);
            }
        }
        return true;
    }

    internal static bool HasRefitBars(Player p, int count = 2)
    {
        var cost = new MaterialCost(ModContent.ItemType<CeramiteBar>(), count, "MatCeramite");
        return CountOwned(p, in cost) >= count;
    }

    internal static bool TryConsumeRefitBars(Player p, int count = 2)
    {
        var costs = new[] { new MaterialCost(ModContent.ItemType<CeramiteBar>(), count, "MatCeramite") };
        return TryConsumeMaterials(p, costs);
    }

    // Progression-scaled damage so Colossus is formidable against Hardmode, Champion, and endgame bosses
    // without breaking earlier tiers.
    internal static float ProgressionScale()
    {
        float mult = 1f;
        if (NPC.downedPlantBoss) mult += 0.16f;
        if (NPC.downedGolemBoss) mult += 0.16f;
        if (NPC.downedAncientCultist) mult += 0.18f;
        if (NPC.downedMoonlord) mult += 0.24f;
        return mult;
    }

    internal static int PlasmaDamage(bool overclocked)
    {
        int baseDmg = overclocked ? 335 : 275;
        return (int)MathF.Round(baseDmg * ProgressionScale());
    }

    internal static int SiegeBeamDamage()
    {
        return (int)MathF.Round(460f * ProgressionScale());
    }

    internal static int SiegeImpactDamage()
    {
        return (int)MathF.Round(680f * ProgressionScale());
    }

    internal static int SentryDamage()
    {
        return (int)MathF.Round(155f * ProgressionScale());
    }

    internal static int TouchdownDamage()
    {
        return (int)MathF.Round(190f * ProgressionScale());
    }
}
