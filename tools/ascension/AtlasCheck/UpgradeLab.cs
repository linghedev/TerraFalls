using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Warhammer40kMod.Common.Ascension;

namespace AtlasCheck;

public sealed partial class Check
{
    // A separate 1.2 field copy. Add wiring at the first three sky search columns,
    // then compare the fixtures, world chests and all destinations after a real quit.
    private static IEnumerable<Point> LegacyWires()
    {
        foreach (float anchor in new[] { .36f, .22f, .78f })
            for (int y = 62; y < Math.Min(194, (int)Main.worldSurface - 18); y += 9)
                yield return new Point((int)(Main.maxTilesX * anchor), y);
    }

    private static string LegacyChestList() => string.Join("|",
        Main.chest.Where(c => c != null).OrderBy(c => c.x).ThenBy(c => c.y)
            .Select(c => $"{c.x}/{c.y}/" + string.Join(",", c.item.Select(it =>
                it == null || it.IsAir ? "-" : $"{it.type}.{it.stack}.{it.prefix}"))));

    private static string Digest(string content) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content)));

    private IEnumerable<int> TestUpgrade()
    {
        var wires = LegacyWires().ToArray();
        string before = LegacyChestList();
        bool first = Mode=="Upgrade";
        if (first)
        {
            Checkpoint("no-implicit-build", BastionMap.PlacedSiteCount==0 && BastionMap.PlacedPostCount==0);
            foreach (var q in wires)
            {
                Tile t = Main.tile[q.X, q.Y];
                t.RedWire = true;
            }
            Checkpoint("canary-ready", wires.Length>=12 && wires.All(q=>Main.tile[q.X,q.Y].RedWire));
            for (int i=0; i<5; i++)
            {
                Conquest.Send(1,0,i);
                yield return 75;
                Checkpoint("build-"+i,BastionMap.HasSite(i),Conquest.Status(1,P,i));
            }
        }
        Checkpoint("wiring-kept",wires.Length>=12 && wires.All(q=>Main.tile[q.X,q.Y].RedWire), $"n={wires.Length}");
        Checkpoint("chest-inventory-kept",before.Length>0 && before==LegacyChestList(), $"n={Main.chest.Count(c=>c!=null)}");
        var sites=Enumerable.Range(0,5).Select(BastionMap.Bounds).ToArray();
        var posts=Enumerable.Range(0,34).Select(Conquest.Post).ToArray();
        Checkpoint("sites-clear-wires",sites.All(b=>b.Width>0 && b.Height>0 && !wires.Any(q=>b.Contains(q))));
        Checkpoint("all-jump-points",posts.Distinct().Count()==34 && !posts.Contains(Vector2.Zero)
            && posts.Select((p,i)=>sites[Conquest.Home(i)].Contains((int)p.X/16,(int)p.Y/16)).All(v=>v));
        string state=Digest(string.Join("|",sites.Select(r=>r.ToString()))+"|"+string.Join("|",posts.Select(p=>p.ToString()))+"|"+before);
        Log("upgrade_signature",new {state,wireCount=wires.Length, chests=Main.chest.Count(c=>c!=null)});
        if (first)
        {
            yield return 40;
            WorldGen.SaveAndQuit(()=>Main.QueueMainThreadAction(()=>Complete()));
            yield return 1200;
            throw new InvalidOperationException("Upgrade save timed out");
        }
        for(int i=0;i<5;i++)
        {
            Conquest.Send(63,0,i);
            yield return 76;
            Checkpoint("reload-visit-"+i,Conquest.Near(P,i,235) && !Collision.SolidCollision(P.position,P.width,P.height));
        }
    }
}
