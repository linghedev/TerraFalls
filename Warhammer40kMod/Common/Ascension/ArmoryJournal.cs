using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Warhammer40kMod.Common.Ascension;

// A local collection checklist, independent of world-owned faction ranks.
// Receiving an item from another player can fill a page but never authorizes
// a trial, a recipe, a reward, or a stat increase.
public sealed class ArmoryJournal : ModPlayer
{
    private static readonly Dictionary<int,string> Names = new();
    private readonly HashSet<string> _seen = new(StringComparer.Ordinal);
    private const string SaveKey="armorySeen";

    internal static void IndexWeapons()
    {
        Names.Clear();
        for (int i=0;i<AtlasIndex.Count(6);i++)
        {
            int id=AtlasIndex.Library(i);
            if (ItemLoader.GetItem(id) is { } item) Names[id]=item.Name;
        }
    }
    internal static void Release()=>Names.Clear();
    public override void Initialize()=>_seen.Clear();
    public override void LoadData(TagCompound tag)
    {
        _seen.Clear();
        foreach (string name in tag.GetList<string>(SaveKey))
            if (Names.ContainsValue(name)) _seen.Add(name);
    }
    public override void SaveData(TagCompound tag)
    {
        if (_seen.Count!=0) tag[SaveKey]=_seen.OrderBy(n=>n,StringComparer.Ordinal).ToList();
    }

    private void Inspect(Item[] items)
    {
        if (items==null) return;
        foreach (var item in items)
            if (item is { stack: >0 } && Names.TryGetValue(item.type,out var name)) _seen.Add(name);
    }
    private bool Local=>!Main.dedServ && Player.whoAmI==Main.myPlayer && Conquest.Clean(Player);
    public override void OnEnterWorld()
    {
        if (!Local) return;
        Inspect(Player.inventory);
        Inspect(Player.bank?.item);
        Inspect(Player.bank2?.item);
        Inspect(Player.bank3?.item);
        Inspect(Player.bank4?.item);
    }
    public override void PostUpdate()
    {
        if (_seen.Count==Names.Count || !Local) return;
        Inspect(Player.inventory);
        if (Main.mouseItem is {stack:>0} hand && Names.TryGetValue(hand.type,out var name)) _seen.Add(name);
    }
    public bool Recorded(int type)=>Names.TryGetValue(type,out var name) && _seen.Contains(name);
}
