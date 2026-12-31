using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Content.Doctrines;

namespace Warhammer40kMod.Common.Systems;

internal enum LegionNetOp : byte
{
    SelectRequest = 1,
    CastRequest = 2,
    RestoreState = 3,
    HitReport = 4,
    DiveImpact = 5,
    SyncPlayerState = 10,
    AuthorizedProjectile = 11,
    CastVisual = 12,
    MasteryNotify = 13,
    SyncNpcMarks = 14,
    HealNotify = 15,
    ShieldIntercept = 16
}

// Partial extension of FieldOrders for PacketKind 83 (Legions).
// Integrator wires `(PacketKind)83 => ReceiveLegions(reader, sender)` into FieldOrders.Receive.
internal static partial class FieldOrders
{
    internal const PacketKind LegionsPacketKind = (PacketKind)83;

    private static ModPacket LegionsPacket(LegionNetOp op)
    {
        ModPacket packet = Packet(LegionsPacketKind);
        packet.Write((byte)op);
        return packet;
    }

    internal static void SendLegionSelect(LegionId id)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        ModPacket packet = LegionsPacket(LegionNetOp.SelectRequest);
        packet.Write((byte)id);
        packet.Send();
    }

    internal static void SendLegionCast(Vector2 aimWorld)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        if (!float.IsFinite(aimWorld.X) || !float.IsFinite(aimWorld.Y)) return;
        ModPacket packet = LegionsPacket(LegionNetOp.CastRequest);
        packet.Write(aimWorld.X);
        packet.Write(aimWorld.Y);
        packet.Send();
    }

    internal static void SendLegionRestore(LegionId selected, uint unlockedMask, ushort cooldownTicks, int[] masteryXp)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        ModPacket packet = LegionsPacket(LegionNetOp.RestoreState);
        packet.Write((byte)selected);
        packet.Write(unlockedMask);
        packet.Write(cooldownTicks);
        for (int i = 0; i < LegionCatalog.Count; i++)
        {
            int xp = masteryXp != null && i < masteryXp.Length ? masteryXp[i] : 0;
            packet.Write((ushort)Math.Clamp(xp, 0, 9999));
        }
        packet.Send();
    }

    internal static void SendHitReport(int npcIndex, int projIdentity)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        if ((uint)npcIndex >= Main.maxNPCs || projIdentity < 0 || projIdentity > short.MaxValue) return;
        ModPacket packet = LegionsPacket(LegionNetOp.HitReport);
        packet.Write((short)npcIndex);
        packet.Write((short)projIdentity);
        packet.Send();
    }

    internal static void SendDiveImpact(Vector2 impactWorld)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        if (!float.IsFinite(impactWorld.X) || !float.IsFinite(impactWorld.Y)) return;
        ModPacket packet = LegionsPacket(LegionNetOp.DiveImpact);
        packet.Write(impactWorld.X);
        packet.Write(impactWorld.Y);
        packet.Send();
    }

    internal static void BroadcastLegionState(DoctrinePlayer dp, int toWho = -1)
    {
        if (Main.netMode != NetmodeID.Server || dp?.Player == null || !dp.Player.active) return;
        ModPacket packet = LegionsPacket(LegionNetOp.SyncPlayerState);
        packet.Write((byte)dp.Player.whoAmI);
        packet.Write((byte)dp.SelectedLegion);
        packet.Write(dp.UnlockedMask);
        packet.Write((ushort)Math.Clamp(dp.CooldownTicks, 0, 6000));
        packet.Write((byte)dp.ActiveArtLegion);
        packet.Write((ushort)Math.Clamp(dp.ActiveTicks, 0, 1200));
        packet.Write((ushort)Math.Clamp(dp.ActiveMaxTicks, 0, 1200));
        packet.Write((byte)dp.GetRank(dp.SelectedLegion));
        packet.Write((ushort)Math.Clamp(dp.GetXp(dp.SelectedLegion), 0, 9999));
        packet.Send(toWho);
    }

    internal static void BroadcastLegionVisual(Player actor, LegionId legion, Vector2 aimWorld, int rank, Vector2 resolvedDest, byte movementFlags)
    {
        if (Main.netMode != NetmodeID.Server || actor == null || !actor.active) return;
        ModPacket packet = LegionsPacket(LegionNetOp.CastVisual);
        packet.Write((byte)actor.whoAmI);
        packet.Write((byte)legion);
        packet.Write(aimWorld.X);
        packet.Write(aimWorld.Y);
        packet.Write((byte)Math.Clamp(rank, 1, LegionCatalog.MaxRank));
        packet.Write(resolvedDest.X);
        packet.Write(resolvedDest.Y);
        packet.Write(movementFlags);
        packet.Send();
    }

    internal static void SendMasteryUpdate(Player actor, LegionId legion, int xp, bool rankedUp)
    {
        if (Main.netMode != NetmodeID.Server || actor == null || !actor.active) return;
        ModPacket packet = LegionsPacket(LegionNetOp.MasteryNotify);
        packet.Write((byte)legion);
        packet.Write((ushort)Math.Clamp(xp, 0, 9999));
        packet.Write(rankedUp);
        packet.Send(actor.whoAmI);
    }

    internal static void BroadcastNpcMarks(NPC npc)
    {
        if (Main.netMode != NetmodeID.Server || npc == null || !npc.active || (uint)npc.whoAmI >= Main.maxNPCs) return;
        var tracker = npc.GetGlobalNPC<DoctrineCombatNpc>();
        ModPacket packet = LegionsPacket(LegionNetOp.SyncNpcMarks);
        packet.Write((short)npc.whoAmI);
        packet.Write((ushort)Math.Clamp(tracker.PrescienceTicks, 0, 600));
        packet.Write((ushort)Math.Clamp(tracker.TerrorTicks, 0, 600));
        packet.Write((ushort)Math.Clamp(tracker.LitanyTicks, 0, 600));
        packet.Send();
    }

    internal static void SendHealUpdate(Player actor, byte amount)
    {
        if (Main.netMode != NetmodeID.Server || actor == null || !actor.active || amount == 0) return;
        ModPacket packet = LegionsPacket(LegionNetOp.HealNotify);
        packet.Write((byte)Math.Clamp((int)amount, 1, 42));
        packet.Send(actor.whoAmI);
    }

    internal static void BroadcastShieldIntercept(int projIdentity, int ownerWhoAmI, int count, Vector2 hitPos)
    {
        if (Main.netMode != NetmodeID.Server || (uint)ownerWhoAmI >= Main.maxPlayers) return;
        if (projIdentity < 0 || projIdentity > short.MaxValue || !float.IsFinite(hitPos.X) || !float.IsFinite(hitPos.Y)) return;
        ModPacket packet = LegionsPacket(LegionNetOp.ShieldIntercept);
        packet.Write((short)projIdentity);
        packet.Write((byte)ownerWhoAmI);
        packet.Write((byte)Math.Clamp(count, 0, 32));
        packet.Write(hitPos.X);
        packet.Write(hitPos.Y);
        packet.Send();
    }

    internal static void SpawnDoctrineProjectile(
        Player owner,
        Vector2 start,
        Vector2 velocity,
        int projType,
        int damage,
        float knockback,
        float ai0 = 0f,
        float ai1 = 0f,
        float ai2 = 0f)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || owner == null || !owner.active || owner.dead || owner.ghost)
            return;

        if (!IsAllowedDoctrineProjectile(projType))
            return;

        if (!float.IsFinite(start.X) || !float.IsFinite(start.Y) || !float.IsFinite(velocity.X) || !float.IsFinite(velocity.Y))
            return;

        if (Main.netMode == NetmodeID.Server)
        {
            ModPacket packet = LegionsPacket(LegionNetOp.AuthorizedProjectile);
            packet.Write(projType);
            packet.Write(start.X);
            packet.Write(start.Y);
            packet.Write(velocity.X);
            packet.Write(velocity.Y);
            packet.Write(Math.Clamp(damage, 1, 2000));
            packet.Write(Math.Clamp(knockback, 0f, 20f));
            packet.Write(ai0);
            packet.Write(ai1);
            packet.Write(ai2);
            packet.Send(owner.whoAmI);
            return;
        }

        Projectile.NewProjectile(
            owner.GetSource_Misc("wh40k_doctrine"),
            start,
            velocity,
            projType,
            Math.Clamp(damage, 1, 2000),
            Math.Clamp(knockback, 0f, 20f),
            owner.whoAmI,
            ai0,
            ai1,
            ai2);
    }

    internal static bool IsAllowedDoctrineProjectile(int type)
        => type == ModContent.ProjectileType<DoctrineShockwaveProj>()
        || type == ModContent.ProjectileType<DoctrineLanceProj>()
        || type == ModContent.ProjectileType<DoctrineBladeProj>()
        || type == ModContent.ProjectileType<DoctrineZoneProj>();

    internal static void ReceiveLegions(BinaryReader reader, int sender)
    {
        try
        {
            var op = (LegionNetOp)reader.ReadByte();
            if (Main.netMode == NetmodeID.Server)
            {
                if ((uint)sender >= Main.maxPlayers) return;
                Player player = Main.player[sender];
                if (!player.active) return;
                var dp = player.GetModPlayer<DoctrinePlayer>();

                switch (op)
                {
                    case LegionNetOp.SelectRequest:
                    {
                        byte rawId = reader.ReadByte();
                        if (rawId >= LegionCatalog.Count || player.dead || player.ghost) return;
                        dp.ServerHandleSelect((LegionId)rawId);
                        break;
                    }
                    case LegionNetOp.CastRequest:
                    {
                        Vector2 aim = new(reader.ReadSingle(), reader.ReadSingle());
                        if (player.dead || player.ghost) return;
                        if (!float.IsFinite(aim.X) || !float.IsFinite(aim.Y)) return;
                        dp.ServerHandleCast(aim);
                        break;
                    }
                    case LegionNetOp.RestoreState:
                    {
                        byte rawSelected = reader.ReadByte();
                        uint savedMask = reader.ReadUInt32();
                        ushort savedCooldown = reader.ReadUInt16();
                        ushort[] savedXp = new ushort[LegionCatalog.Count];
                        for (int i = 0; i < LegionCatalog.Count; i++)
                            savedXp[i] = reader.ReadUInt16();
                        dp.ServerHandleRestore(rawSelected, savedMask, savedCooldown, savedXp);
                        break;
                    }
                    case LegionNetOp.HitReport:
                    {
                        short npcIndex = reader.ReadInt16();
                        short projIdentity = reader.ReadInt16();
                        if (player.dead || player.ghost) return;
                        dp.ServerHandleHitReport(npcIndex, projIdentity);
                        break;
                    }
                    case LegionNetOp.DiveImpact:
                    {
                        Vector2 impactPos = new(reader.ReadSingle(), reader.ReadSingle());
                        if (player.dead || player.ghost) return;
                        if (!float.IsFinite(impactPos.X) || !float.IsFinite(impactPos.Y)) return;
                        dp.ServerHandleDiveImpact(impactPos);
                        break;
                    }
                }
            }
            else if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                switch (op)
                {
                    case LegionNetOp.SyncPlayerState:
                    {
                        byte who = reader.ReadByte();
                        byte sel = reader.ReadByte();
                        uint mask = reader.ReadUInt32();
                        ushort cd = reader.ReadUInt16();
                        byte actLegion = reader.ReadByte();
                        ushort actTicks = reader.ReadUInt16();
                        ushort actMax = reader.ReadUInt16();
                        byte rank = reader.ReadByte();
                        ushort xp = reader.ReadUInt16();
                        if (who >= Main.maxPlayers || sel >= LegionCatalog.Count || actLegion >= LegionCatalog.Count)
                            return;
                        Player target = Main.player[who];
                        if (!target.active) return;
                        target.GetModPlayer<DoctrinePlayer>().ClientReceiveSync(
                            (LegionId)sel, mask, cd, (LegionId)actLegion, actTicks, actMax, rank, xp);
                        break;
                    }
                    case LegionNetOp.AuthorizedProjectile:
                    {
                        int projType = reader.ReadInt32();
                        Vector2 start = new(reader.ReadSingle(), reader.ReadSingle());
                        Vector2 vel = new(reader.ReadSingle(), reader.ReadSingle());
                        int dmg = reader.ReadInt32();
                        float kb = reader.ReadSingle();
                        float a = reader.ReadSingle();
                        float b = reader.ReadSingle();
                        float c = reader.ReadSingle();

                        Player local = Main.LocalPlayer;
                        if (!IsAllowedDoctrineProjectile(projType) || local == null || !local.active || local.dead || local.ghost)
                            return;
                        if (!float.IsFinite(start.LengthSquared()) || !float.IsFinite(vel.LengthSquared())
                            || !float.IsFinite(kb + a + b + c))
                            return;
                        Projectile.NewProjectile(
                            local.GetSource_Misc("wh40k_doctrine"),
                            start,
                            vel,
                            projType,
                            Math.Clamp(dmg, 1, 2000),
                            Math.Clamp(kb, 0f, 20f),
                            local.whoAmI,
                            a,
                            b,
                            c);
                        break;
                    }
                    case LegionNetOp.CastVisual:
                    {
                        byte who = reader.ReadByte();
                        byte rawLegion = reader.ReadByte();
                        Vector2 aim = new(reader.ReadSingle(), reader.ReadSingle());
                        byte rank = reader.ReadByte();
                        Vector2 resolvedDest = new(reader.ReadSingle(), reader.ReadSingle());
                        byte movementFlags = reader.ReadByte();
                        if (who >= Main.maxPlayers || rawLegion >= LegionCatalog.Count) return;
                        if (!float.IsFinite(aim.X) || !float.IsFinite(aim.Y) || !float.IsFinite(resolvedDest.X) || !float.IsFinite(resolvedDest.Y))
                            return;
                        Player actor = Main.player[who];
                        if (!actor.active || actor.dead || actor.ghost) return;
                        actor.GetModPlayer<DoctrinePlayer>().ClientPlayCastEffects(
                            (LegionId)rawLegion, aim, Math.Clamp((int)rank, 1, LegionCatalog.MaxRank), resolvedDest, movementFlags);
                        break;
                    }
                    case LegionNetOp.MasteryNotify:
                    {
                        byte rawLegion = reader.ReadByte();
                        ushort xp = reader.ReadUInt16();
                        bool rankedUp = reader.ReadBoolean();
                        if (rawLegion >= LegionCatalog.Count) return;
                        Main.LocalPlayer.GetModPlayer<DoctrinePlayer>().ClientReceiveMastery((LegionId)rawLegion, xp, rankedUp);
                        break;
                    }
                    case LegionNetOp.SyncNpcMarks:
                    {
                        short npcIndex = reader.ReadInt16();
                        ushort prescience = reader.ReadUInt16();
                        ushort terror = reader.ReadUInt16();
                        ushort litany = reader.ReadUInt16();
                        if ((uint)npcIndex >= Main.maxNPCs) return;
                        NPC npc = Main.npc[npcIndex];
                        if (!npc.active) return;
                        npc.GetGlobalNPC<DoctrineCombatNpc>().ApplySyncedMarks(prescience, terror, litany);
                        break;
                    }
                    case LegionNetOp.HealNotify:
                    {
                        byte amount = reader.ReadByte();
                        Main.LocalPlayer?.GetModPlayer<DoctrinePlayer>()?.ClientReceiveHeal(amount);
                        break;
                    }
                    case LegionNetOp.ShieldIntercept:
                    {
                        short projIdentity = reader.ReadInt16();
                        byte ownerWhoAmI = reader.ReadByte();
                        byte count = reader.ReadByte();
                        Vector2 hitPos = new(reader.ReadSingle(), reader.ReadSingle());
                        if (ownerWhoAmI >= Main.maxPlayers || !float.IsFinite(hitPos.X) || !float.IsFinite(hitPos.Y))
                            return;
                        DoctrineZoneProj.ClientReceiveShieldIntercept(projIdentity, ownerWhoAmI, count, hitPos);
                        break;
                    }
                }
            }
        }
        catch (EndOfStreamException)
        {
            // Safely drop truncated packets.
        }
    }
}
