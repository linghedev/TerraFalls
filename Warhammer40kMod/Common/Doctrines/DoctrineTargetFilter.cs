using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Armor;

namespace Warhammer40kMod.Common.Doctrines;

internal static class DoctrineTargetFilter
{
    internal static bool IsProvingGroundActive()
        => Main.netMode == NetmodeID.SinglePlayer && ProvingGround.Range != null && ProvingGround.Range.Trial != 0;

    internal static bool IsProvingGroundNpc(NPC npc)
        => npc != null && npc.TryGetGlobalNPC<BattleOrigin>(out var origin) && origin.Trial != 0;

    internal static bool CanAffectNpc(NPC npc, Player owner = null, bool allowDead = false)
    {
        if (npc == null)
            return false;
        if (!allowDead && (!npc.active || npc.life <= 0))
            return false;
        if (npc.type <= NPCID.None || npc.lifeMax <= 0)
            return false;
        if (npc.friendly || npc.townNPC || npc.immortal || npc.dontTakeDamage)
            return false;
        if (npc.CountsAsACritter || NPCID.Sets.CountsAsCritter[npc.type])
            return false;
        if (npc.type == NPCID.TargetDummy)
            return false;
        if (npc.damage <= 0 && npc.lifeMax <= 5)
            return false;
        if (IsProvingGroundNpc(npc))
            return false;
        return true;
    }

    internal static bool CanGrantMastery(NPC npc)
    {
        if (IsProvingGroundActive() || Chapters.ChapterWorld.World.Scene.Practice)
            return false;
        if (!CanAffectNpc(npc, allowDead: true))
            return false;
        if (npc.SpawnedFromStatue || npc.lifeMax <= 15)
            return false;
        if (npc.TryGetGlobalNPC<BattleOrigin>(out var origin) && (origin.Test || origin.Trial != 0 || origin.Master != 0 && !npc.boss))
            return false;
        return true;
    }

    internal static bool IsChaosDaemonOrBoss(NPC npc)
    {
        if (npc == null || !npc.active) return false;
        if (npc.boss) return true;
        string name = npc.ModNPC?.Name;
        if (string.IsNullOrEmpty(name))
            return npc.type is NPCID.Demon or NPCID.VoodooDemon or NPCID.RedDevil or NPCID.WallofFlesh;
        return name.Contains("Chaos", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Blood", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Plague", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Nurgle", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Tzeentch", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Slaanesh", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Khorne", StringComparison.OrdinalIgnoreCase)
            || name.Contains("LordOfChange", StringComparison.OrdinalIgnoreCase)
            || name.Contains("GreatUnclean", StringComparison.OrdinalIgnoreCase)
            || name.Contains("KeeperOfSecrets", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Berserker", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Rubric", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Noise", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsXenosOrBoss(NPC npc)
    {
        if (npc == null || !npc.active) return false;
        if (npc.boss) return true;
        string name = npc.ModNPC?.Name;
        if (string.IsNullOrEmpty(name)) return false;
        return name.Contains("Tyranid", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Termagant", StringComparison.OrdinalIgnoreCase)
            || name.Contains("HiveTyrant", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Necron", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Scarab", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Flayed", StringComparison.OrdinalIgnoreCase);
    }

    internal static PowerSuit DetectEquippedSuit(Player player)
    {
        if (player == null || !player.active)
            return PowerSuit.None;

        var armor = player.GetModPlayer<PowerArmor>();
        if (armor.Suit != PowerSuit.None)
            return armor.Suit;

        // Direct fallback for hooks that run before UpdateArmorSets (e.g. ProcessTriggers).
        int head = player.armor[0].type;
        int body = player.armor[1].type;
        int legs = player.armor[2].type;

        if (head == ModContent.ItemType<TerminatorHelmet>()
            && body == ModContent.ItemType<TerminatorBreastplate>()
            && legs == ModContent.ItemType<TerminatorGreaves>())
            return PowerSuit.Terminator;

        int faction = Ascension.Conquest.Suit(player);
        if (faction >= 0) return Ascension.RegaliaCatalog.IsHeavySuit(faction) ? PowerSuit.Terminator : PowerSuit.Astartes;
        if (head == ModContent.ItemType<AstartesHelmet>()
            && body == ModContent.ItemType<AstartesBreastplate>()
            && legs == ModContent.ItemType<AstartesGreaves>())
            return PowerSuit.Astartes;

        return PowerSuit.None;
    }

    internal static int ComputeScaledDamage(Player player, LegionProfile profile, int rank, PowerSuit suit)
    {
        float rankMult = rank switch
        {
            >= 3 => 1.25f,
            2 => 1.12f,
            _ => 1f
        };
        float suitMult = suit == PowerSuit.Terminator ? 1.22f : 1f;
        float progressionMult = 1f;
        if (Main.hardMode) progressionMult += 0.25f;
        if (NPC.downedMechBossAny) progressionMult += 0.15f;
        if (NPC.downedPlantBoss) progressionMult += 0.15f;

        float classMult = 1f;
        if (player != null && player.active)
        {
            var stat = player.GetTotalDamage(profile.ResolvedDamageClass);
            classMult = MathHelper.Clamp(stat.ApplyTo(1f), 0.85f, 2.35f);
        }

        return Math.Max(12, (int)MathF.Round(profile.BaseDamage * rankMult * suitMult * progressionMult * classMult));
    }

    internal static int ComputeCooldown(LegionProfile profile, int rank, PowerSuit suit)
    {
        float mult = rank switch
        {
            >= 3 => 0.84f,
            2 => 0.92f,
            _ => 1f
        };
        if (suit == PowerSuit.Terminator)
            mult *= 0.92f;
        return Math.Max(180, (int)MathF.Round(profile.CooldownTicks * mult));
    }

    internal static int FindNearestValidNpc(Vector2 origin, float maxRange, Player owner = null, bool requireLineOfSight = true, int excludeNpc = -1)
    {
        int best = -1;
        float bestDistSq = maxRange * maxRange;
        foreach (var npc in Main.ActiveNPCs)
        {
            if (npc.whoAmI == excludeNpc || !CanAffectNpc(npc, owner))
                continue;
            float distSq = Vector2.DistanceSquared(origin, npc.Center);
            if (distSq >= bestDistSq)
                continue;
            if (requireLineOfSight && !Collision.CanHitLine(origin, 2, 2, npc.position, npc.width, npc.height))
                continue;
            bestDistSq = distSq;
            best = npc.whoAmI;
        }
        return best;
    }

    internal static Vector2 ClampAim(Player player, Vector2 rawCursor, float maxRange)
    {
        if (!float.IsFinite(rawCursor.X) || !float.IsFinite(rawCursor.Y))
            return player.Center + Vector2.UnitX * player.direction * 200f;
        Vector2 delta = rawCursor - player.Center;
        float lenSq = delta.LengthSquared();
        if (!float.IsFinite(lenSq) || lenSq < 1f)
            return player.Center + Vector2.UnitX * player.direction * 180f;
        float max = Math.Clamp(maxRange, 160f, 960f);
        if (lenSq > max * max)
            return player.Center + Vector2.Normalize(delta) * max;
        return rawCursor;
    }
}
