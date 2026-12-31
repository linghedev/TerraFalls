using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Common.Ascension;

// Ranks are owned by this world's save. Never restore them from a connecting
// client. This follows the character-name convention used for the Knight loan.
public static partial class Conquest
{
    private static readonly Dictionary<string,byte[]> Journal = new(StringComparer.Ordinal);
    internal static uint Records;
    private static byte[] LocalRanks;

    public static bool Won(int bit) => (uint)bit<Routes && (Records & (1u<<bit))!=0;
    public static void Win(int bit,Vector2 where)
    {
        if (Main.netMode==NetmodeID.MultiplayerClient || (uint)bit>=Routes || Won(bit)) return;
        if (Main.netMode==NetmodeID.SinglePlayer && !Clean(Main.LocalPlayer)) return;
        Records |= 1u<<bit;
        SyncWorld();
        if (bit is >=8 and <=11 && (Records&0xF00u)==0xF00u)
            Words.Announce("Ascension.Core.AllFour",Color.Gold);
    }

    private static byte[] Entry(Player p)
    {
        if (p==null || string.IsNullOrEmpty(p.name)) return null;
        if (Main.netMode==NetmodeID.MultiplayerClient) return p.whoAmI==Main.myPlayer ? LocalRanks : null;
        return Journal.GetValueOrDefault(p.name);
    }
    public static int Rank(Player p,int f) => (uint)f<Factions && Entry(p) is { } row ? row[f] : 0;
    public static int Count(Player p)
    {
        int n=0;
        if (Entry(p) is { } ranks) foreach (byte r in ranks) if (r==3) n++;
        return n;
    }
    public static bool Advance(Player p,int f,int from)
    {
        if (Main.netMode==NetmodeID.MultiplayerClient || (uint)f>=Factions || (uint)from>=3 ||
            !Clean(p) || string.IsNullOrWhiteSpace(p.name) || Rank(p,f)!=from) return false;
        if (!Journal.TryGetValue(p.name,out var ranks)) Journal.Add(p.name,ranks=new byte[Factions]);
        ranks[f]=(byte)(from+1);
        if (from==2)
        {
            // Commit first. An inventory-full reward lands beside the player,
            // and a lost piece can be forged separately after a relog.
            if (f<24)
            {
                var doctrine=p.GetModPlayer<DoctrinePlayer>();
                doctrine.UnlockedMask |= 1u<<f;
                DoctrineSystem.SaveServerRecord(doctrine);
                if (Main.netMode==NetmodeID.Server) FieldOrders.BroadcastLegionState(doctrine);
            }
            Give(p,Weapon(f));
            for (int i=0;i<3;i++) Give(p,Armor(f,i));
            Words.Tell(p,"Ascension.Core.Seal",Color.Gold,
                Main.dedServ ? Lang.GetItemName(Weapon(f)).ToNetworkText() : (object)Lang.GetItemNameValue(Weapon(f)));
        }
        SendLedger(p);
        if (Main.netMode==NetmodeID.SinglePlayer && p.whoAmI==Main.myPlayer) Recipe.FindRecipes();
        return true;
    }

    // Only send the receiver's entry. This keeps packets constant size on
    // long-running servers and avoids making a roster of offline characters.
    internal static void SendLedger(Player p)
    {
        if (Main.netMode!=NetmodeID.Server || p==null || (uint)p.whoAmI>=Main.maxPlayers) return;
        var pkt=Packet(0);
        pkt.Write(Entry(p) ?? new byte[Factions]);
        pkt.Send(p.whoAmI);
    }
    private static void ReadLedger(BinaryReader r)
    {
        var bytes=r.ReadBytes(Factions);
        if (bytes.Length!=Factions || Array.Exists(bytes,x=>x>3)) return;
        LocalRanks=bytes;
        if (!Main.gameMenu && Main.LocalPlayer is {active:true}) Recipe.FindRecipes();
    }
    internal static void ClearLedger()
    {
        Journal.Clear();
        Assisted=false;
        LocalRanks=null;
        Records=0;
        ResetCooldowns();
    }
    internal static void Save(TagCompound tag)
    {
        if (Records!=0) tag["routes"]=(int)Records;
        if (Journal.Count==0) return;
        var rows=new List<TagCompound>(Journal.Count);
        foreach (var (name,ranks) in Journal)
            rows.Add(new TagCompound { ["name"]=name, ["seals"]=(byte[])ranks.Clone() });
        tag["outposts"]=rows;
    }
    internal static void Load(TagCompound tag)
    {
        ClearLedger();
        Records=(uint)tag.GetInt("routes") & ((1u<<Routes)-1u);
        foreach (var row in tag.GetList<TagCompound>("outposts"))
        {
            string name=row.GetString("name");
            if (string.IsNullOrWhiteSpace(name)) continue;
            var raw=row.GetByteArray("seals");
            var ranks=new byte[Factions];
            for (int f=0;f<Math.Min(raw.Length,Factions);f++)
                if (raw[f]<=3) ranks[f]=raw[f];
            Journal[name]=ranks;
        }
    }
}

public sealed class ExpeditionLedger : ModSystem
{
    public override void PostSetupContent() => Conquest.Index(Mod);
    public override void PreUpdatePlayers() => Conquest.UpdatePractice();
    public override void Unload() { Conquest.ClearLedger(); Conquest.Release(); }
    public override void ClearWorld() => Conquest.ClearLedger();
    public override void OnWorldUnload() => Conquest.ClearLedger();
    public override void SaveWorldData(TagCompound tag) => Conquest.Save(tag);
    public override void LoadWorldData(TagCompound tag) => Conquest.Load(tag);
    public override void NetSend(BinaryWriter writer) => writer.Write(Conquest.Records);
    public override void NetReceive(BinaryReader reader) => Conquest.Records=reader.ReadUInt32();

    public override void AddRecipes()
    {
        for (int i=0;i<Conquest.Factions;i++)
        {
            int f=i;
            var text=Language.GetText(Words.Root+"Ascension.Core.Refit"+f);
            var condition=new Condition(text,()=>!Main.dedServ && Conquest.Rank(Main.LocalPlayer,f)==3);
            for (int piece=0;piece<4;piece++)
            {
                int type=piece==3 ? Conquest.Weapon(f) : Conquest.Armor(f,piece);
                Recipe.Create(type).AddIngredient<CeramiteBar>(piece switch {0=>5,1=>10,2=>7,_=>9})
                    .AddIngredient<WarpEssence>(piece==3?4:2)
                    .AddTile<ImperialForge>().AddCondition(condition).Register();
            }
        }
    }
}
public sealed class ExpeditionReader : ModPlayer
{
    public override void SyncPlayer(int toWho,int fromWho,bool newPlayer)
    {
        if (Main.netMode==NetmodeID.Server && (toWho==Player.whoAmI || toWho<0))
            Conquest.SendLedger(Player);
    }
    public override void PlayerDisconnect() => ModContent.GetInstance<StarRoutes>().Depart(Player.whoAmI);
    public override void OnEnterWorld()
    {
        if (Main.netMode==NetmodeID.MultiplayerClient) Conquest.Send(63,3);
    }
}
