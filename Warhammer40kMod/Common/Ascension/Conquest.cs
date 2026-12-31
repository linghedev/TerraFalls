using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Chapters;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Oaths;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Common.Ascension;

// One request format, one authority. A client can propose a command and an
// aim point. Only the server selects the acting player and mutates progress.
public abstract class Expedition : ModSystem
{
    public abstract int Channel { get; }
    public virtual bool IsBattle => false;
    public virtual void Handle(Player p, int action, int value, Vector2 aim) { }
    public virtual void Read(BinaryReader reader) { }
    public virtual string Status(Player p, int value) => "";
}

public static partial class Conquest
{
    public const int Factions = 34;
    public const int Sites = 5;
    public const int Weapons = 94;
    public const int Routes = 26;
    private const PacketKind Kind = (PacketKind)93;
    private static readonly byte[] Homes = [1,0,3,0,1,2,0,2,4,1,2,4,3,3,4,0,1,4,1,1,3,2,4,3,0,0,1,2,2,3,3,4,2,4];
    private static readonly Color[] Accents = [
        new(170,192,106), new(248,204,90), new(248,126,96), new(243,90,62), new(205,164,111),
        new(217,98,204), new(207,128,255), new(114,255,161), new(173,217,96), new(102,224,252)];
    private static readonly Expedition[] Orders = new Expedition[64];
    private static readonly int[] Arms = new int[Weapons];
    private static readonly int[] Rig = new int[Factions*3];
    private static readonly Dictionary<int,int> ByPiece = new();
    // Join-time ledger and character reads can arrive on the same tick. Keep
    // their rate limits independent from each other and from combat input.
    private static readonly ulong[,] Gates = new ulong[Main.maxPlayers,3];
    internal static void ResetCooldowns() => Array.Clear(Gates);

    public static string Faction(int f) => (uint)f < 24 ? DoctrineText.LegionName((LegionId)f) :
        (uint)f < Factions ? Words.Text("Ascension.Core.F"+f) : "";
    internal static object FactionTag(int f) => (uint)f<24
        ? Words.Arg($"Doctrines.Legions.{LegionCatalog.Get((LegionId)f).Key}.Name")
        : (uint)f<Factions ? Words.Arg("Ascension.Core.F"+f) : "";
    public static Color Tint(int f) => (uint)f < 24 ? LegionCatalog.Get((LegionId)f).Primary :
        (uint)f < Factions ? Accents[f-24] : Color.Goldenrod;
    public static int Home(int f) => (uint)f < Factions ? Homes[f] : -1;
    public static Vector2 Site(int s) => (uint)s < Sites ? BastionMap.Site(s) : Vector2.Zero;
    public static Vector2 Post(int f) => (uint)f < Factions ? BastionMap.Post(f) : Vector2.Zero;
    public static bool Near(Player p, int site, float range = 1350f) => InReach(p, Site(site), range);
    public static bool At(Player p, int faction, float range = 200f) => InReach(p, Post(faction), range);
    private static bool InReach(Player p, Vector2 target, float range) =>
        target != Vector2.Zero && p is { active:true } && p.DistanceSQ(target) <= range * range;
    public static int Weapon(int i) => (uint)i < Weapons ? Arms[i] : 0;
    public static int Armor(int f, int slot) => (uint)f < Factions && (uint)slot < 3 ? Rig[f*3+slot] : 0;
    public static int Piece(int type) => ByPiece.GetValueOrDefault(type,-1);
    public static int Suit(Player p)
    {
        if (p?.armor is not { Length: >=3 } gear || !ByPiece.TryGetValue(gear[0].type, out int f)) return -1;
        return gear[0].type==Armor(f,0) && gear[1].type==Armor(f,1) && gear[2].type==Armor(f,2) ? f : -1;
    }
    public static bool Suited(Player p) => p is {active:true} &&
        (Suit(p)>=0 || DoctrineTargetFilter.DetectEquippedSuit(p)!=PowerSuit.None);
    // Debug controls are local to single-player. Hold the practice flag all the
    // way through the outro so turning off flight or god mode cannot earn a clear.
    internal static bool Assisted { get; private set; }
    internal static void Practice(Player p)
    {
        if (Assisted || Main.netMode!=NetmodeID.SinglePlayer || p is not {active:true} ||
            p.whoAmI!=Main.myPlayer || !NewBattle) return;
        Assisted=true;
        Words.Tell(p,"Ascension.Core.Practice",Color.Gold);
    }

    internal static void UpdatePractice()
    {
        if (Main.netMode!=NetmodeID.SinglePlayer || !NewBattle) { Assisted=false; return; }
        if (!Assisted && Main.LocalPlayer is {active:true} p && OathValidator.IsDebugOrTrialBlocked(p))
            Practice(p);
    }

    public static bool Clean(Player p) => !Assisted && p is { active:true, dead:false, ghost:false } &&
        !OathValidator.IsDebugOrTrialBlocked(p);
    public static bool NewBattle
    {
        get
        {
            foreach (var module in Orders) if (module != null && module.IsBattle) return true;
            return false;
        }
    }
    public static bool Busy => NewBattle || Crusade.World.Blocked(null,true)!=null || ProvingGround.Range.Trial!=0;
    public static Expedition Module(int i) => (uint)i < Orders.Length ? Orders[i] : null;
    public static string Status(int i, Player p, int value=0) => Module(i)?.Status(p,value) ?? "";

    internal static void Index(Mod mod)
    {
        Release();
        foreach (var m in mod.GetContent<Expedition>())
        {
            if (m.Channel is <1 or >=64 or SignalsFeed.Channel || Orders[m.Channel]!=null)
                throw new InvalidDataException("Conflicting expedition channel "+m.Channel);
            Orders[m.Channel]=m;
        }
        for (int i=0; i<Weapons; i++) Arms[i]=mod.Find<ModItem>($"SealWeapon{i:00}").Type;
        ArmoryJournal.IndexWeapons();
        string[] parts=["Helm","Body","Legs"];
        for (int f=0; f<Factions; f++)
            for (int k=0;k<3;k++)
            {
                int t=mod.Find<ModItem>($"Seal{parts[k]}{f:00}").Type;
                Rig[f*3+k]=t;
                ByPiece.Add(t,f);
            }
    }
    internal static void Release()
    {
        ArmoryJournal.Release();
        Array.Clear(Orders);
        Array.Clear(Rig);
        Array.Clear(Arms);
        ByPiece.Clear();
    }

    public static void Give(Player p,int itemType,int stack=1)
    {
        if (Main.netMode!=NetmodeID.MultiplayerClient && p is {active:true}
            && itemType>0 && itemType<ItemLoader.ItemCount && stack>0)
            p.QuickSpawnItem(p.GetSource_GiftOrReward("TerraFalls.Expedition"),itemType,stack);
    }
    public static void SyncWorld()
    {
        if (Main.netMode==NetmodeID.Server) NetMessage.SendData(MessageID.WorldData);
    }
    public static ModPacket Packet(int channel)
    {
        var packet=FieldOrders.Packet(Kind);
        packet.Write((byte)channel);
        return packet;
    }
    public static void Send(int channel, int action=0, int value=0)
    {
        if (Main.gameMenu || Main.netMode==NetmodeID.Server || Module(channel)==null) return;
        var aim=Main.MouseWorld;
        if (Main.netMode==NetmodeID.SinglePlayer) Execute(Main.LocalPlayer,channel,action,value,aim);
        else
        {
            var pkt=Packet(channel);
            pkt.Write(action);
            pkt.Write(value);
            pkt.Write(aim.X);
            pkt.Write(aim.Y);
            pkt.Send();
        }
    }

    internal static void Receive(BinaryReader r,int sender)
    {
        int ch = r.ReadByte();
        if (Main.netMode==NetmodeID.MultiplayerClient)
        {
            if (ch==0) ReadLedger(r);
            else if (ch==SignalsFeed.Channel) SignalsFeed.Read(r);
            else Module(ch)?.Read(r);
            return;
        }
        if (Main.netMode!=NetmodeID.Server || (uint)sender>=Main.maxPlayers || Module(ch)==null) return;
        int action=r.ReadInt32(), value=r.ReadInt32();
        var aim=new Vector2(r.ReadSingle(),r.ReadSingle());
        Execute(Main.player[sender],ch,action,value,aim);
    }

    internal static void Execute(Player p,int channel,int action,int value,Vector2 aim)
    {
        if (Main.netMode==NetmodeID.MultiplayerClient || p is not { active:true, dead:false, ghost:false }
            || p.CCed || p.noItems || (uint)p.whoAmI>=Main.maxPlayers || Module(channel) is not Expedition module
            || (uint)action > 255 || (uint)value>65535 || !float.IsFinite(aim.X) || !float.IsFinite(aim.Y)) return;
        if (Main.netMode==NetmodeID.Server)
        {
            int lane = (channel,action) switch { (63,3)=>1, (7,99)=>2, _=>0 };
            if (Gates[p.whoAmI,lane]>Main.GameUpdateCount) return;
            Gates[p.whoAmI,lane]=Main.GameUpdateCount+(lane==0?4u:30u);
        }
        aim=Vector2.Clamp(aim,Vector2.One*16,new Vector2(Main.maxTilesX-1,Main.maxTilesY-1)*16);
        if (!Clean(p) && !module.IsBattle && channel!=63)
        {
            Words.Tell(p,"Ascension.Core.EndDrill",Color.Orange);
            return;
        }
        if (channel==1 && Main.netMode==NetmodeID.Server && !ModContent.GetInstance<ExpeditionPolicy>().AllowLegacyConstruction)
        {
            Words.Tell(p,"Ascension.Core.Locked",Color.Orange);
            return;
        }
        module.Handle(p,action,value,aim);
    }
}
