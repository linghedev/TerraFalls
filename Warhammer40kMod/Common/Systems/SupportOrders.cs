using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Common.Systems;

internal static partial class FieldOrders
{
    static partial void Support(Player actor, Order order, Vector2 cursor, bool sandbox)
    {
        var pilot = actor.GetModPlayer<WalkerPilot>();
        if (pilot.Model != Order.None) return;
        if (order is Order.Dreadnought or Order.Knight)
        {
            pilot.Deploy(order, sandbox);
            return;
        }
        if (pilot.RadioDelay > 0 && !sandbox)
        {
            Words.Tell(actor, "Support.Recharging", Color.Orange, (pilot.RadioDelay + 59) / 60);
            return;
        }
        if (!actor.ZoneOverworldHeight || !WorldGen.InWorld((int)cursor.X / 16, (int)cursor.Y / 16, 24))
        {
            Words.Tell(actor, "Campaign.Surface", Color.Orange);
            return;
        }

        bool confirm = order == Order.Orbital && pilot.MarkTime > 0;
        Vector2 target = confirm ? pilot.Mark : cursor;
        if (actor.DistanceSQ(target) > 940 * 940 || target.Y > Main.worldSurface * 16 + 120)
        {
            Words.Tell(actor, "Support.Range", Color.Orange);
            return;
        }
        if (!confirm)
        {
            bool pod = order == Order.Supply;
            if (!Crusade.Ground(target, out target, pod ? 66 : 12, pod ? 86 : 20, 12, 44))
            {
                Words.Tell(actor, "Campaign.NoGround", Color.Orange);
                return;
            }
            if (order == Order.Orbital)
            {
                pilot.Mark = target;
                pilot.MarkTime = 480;
                pilot.Sync();
                BattleEffects.Play("Lock", target, .82f, -.06f);
                Words.Tell(actor, "Support.Marked", Color.Gold);
                return;
            }
        }
        int id = Projectile.NewProjectile(actor.GetSource_Misc(sandbox ? "wh40k_test_support" : "wh40k_radio"),
            target, Vector2.Zero, ModContent.ProjectileType<Inbound>(), 0, 0, Main.myPlayer, (int)order, 0, actor.whoAmI + 1);
        if (id >= Main.maxProjectiles) return;
        pilot.MarkTime = 0;
        pilot.RadioDelay = sandbox ? 0 : order switch { Order.Supply => 2700, Order.Airstrike => 2100, _ => 3600 };
        pilot.Sync();
        if (confirm) BattleEffects.Play("Lock", target, .86f, .24f);
        Words.Announce("Support.Incoming" + order, order == Order.Orbital ? Color.OrangeRed : Color.LightSkyBlue);
    }

    static partial void ReadInput(Player player, BinaryReader reader)
    {
        var pilot = player.GetModPlayer<WalkerPilot>();
        pilot.Input(reader.ReadByte(), new Vector2(reader.ReadSingle(), reader.ReadSingle()));
    }

    static partial void ReadWalker(BinaryReader reader)
    {
        byte id = reader.ReadByte();
        if (id >= Main.maxPlayers) return;
        Main.player[id].GetModPlayer<WalkerPilot>().Receive(reader);
    }

    // The server chooses the firing time, target, cost and damage. Terraria
    // assigns ai[] and allocates a unique projectile identity on the owner,
    // so only the firing client should create a player-owned friendly shot.
    internal static void Friendly(Player player, Vector2 start, Vector2 speed, int type,
        int damage, float knockback, float a = 0, float b = 0, float c = 0)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !player.active || player.dead || player.ghost) return;
        if (Main.netMode == NetmodeID.Server)
        {
            var packet = Packet(PacketKind.AuthorizedShot);
            packet.Write(type);
            packet.Write(start.X);
            packet.Write(start.Y);
            packet.Write(speed.X);
            packet.Write(speed.Y);
            packet.Write(damage);
            packet.Write(knockback);
            packet.Write(a);
            packet.Write(b);
            packet.Write(c);
            packet.Send(player.whoAmI);
            return;
        }
        var source = player.GetSource_Misc(player.GetModPlayer<WalkerPilot>().Practice ?
            "wh40k_test_support" : "wh40k_support");
        Projectile.NewProjectile(source, start, speed, type, damage, knockback, player.whoAmI, a, b, c);
    }

    private static void ReadShot(BinaryReader reader)
    {
        int type = reader.ReadInt32();
        if (type != ModContent.ProjectileType<CannonShell>() && type != ModContent.ProjectileType<SupportRocket>() &&
            type != ModContent.ProjectileType<SupportPulse>() && type != ModContent.ProjectileType<SeismicWave>()) return;
        var start = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        var speed = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        int damage = reader.ReadInt32();
        float knockback = reader.ReadSingle();
        float a = reader.ReadSingle(), b = reader.ReadSingle(), c = reader.ReadSingle();
        Player owner = Main.LocalPlayer;
        if (!owner.active || owner.dead || owner.ghost || !float.IsFinite(start.LengthSquared()) ||
            !float.IsFinite(speed.LengthSquared()) || !float.IsFinite(knockback + a + b + c)) return;
        Projectile.NewProjectile(owner.GetSource_Misc("wh40k_support"), start, speed, type,
            damage, knockback, owner.whoAmI, a, b, c);
    }
}
