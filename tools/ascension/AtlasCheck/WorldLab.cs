using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Localization;
using Warhammer40kMod.Common.Ascension;

namespace AtlasCheck;

public sealed partial class Check
{
    private static bool HasAgent(int f)
    {
        foreach(var n in Main.ActiveNPCs)
            if (n.ModNPC is EnvoysEmissary w && w.FactionId==f && w.CanChat() &&
                Vector2.DistanceSquared(n.Center,Conquest.Post(f))<200*200) return true;
        return false;
    }
    private IEnumerable<int> TestWorld()
    {
        var game=ModLoader.GetMod("Warhammer40kMod");
        var items=game.GetContent<ModItem>().ToArray();
        var all=game.GetContent<ModNPC>().ToArray();
        var powers=game.GetContent<ModProjectile>().ToArray();
        var recipes=Main.recipe.Take(Recipe.numRecipes).Where(r=>r.Mod==game).ToArray();
        var weapons=items.Where(m=>m.Item.damage>0 && m.Item.ammo==0).Select(m=>m.Name).ToArray();
        var unknown=items.Where(m=>!Language.Exists("Mods.Warhammer40kMod.Items."+m.Name+".DisplayName")).Select(m=>m.Name).ToArray();
        Checkpoint("all-items-localized",unknown.Length==0,string.Join(", ",unknown));
        Log("inventory",new{items=items.Length,recipes=recipes.Length,npc=all.Length,projectiles=powers.Length,
            weapons, bosses=all.Where(m=>m.NPC.boss).Select(m=>m.Name).ToArray(), weaponCount=weapons.Length});
        var distinct=new HashSet<int>();
        for(int i=0;i<94;i++)distinct.Add(Conquest.Weapon(i));
        for(int i=0;i<34;i++)for(int j=0;j<3;j++)distinct.Add(Conquest.Armor(i,j));
        Checkpoint("all-kits",distinct.Count==196 && !distinct.Contains(0));
        var crafted=distinct.Where(id=>recipes.All(r=>r.createItem.type!=id)).ToArray();
        Checkpoint("all-blueprints",crafted.Length==0,string.Join(",",crafted));
        for(int i=1;i<=17;i++)Checkpoint("channel-"+i,Conquest.Module(i)?.Channel==i);
        if(Mode=="Retrofit")
        {
            Checkpoint("old-pristine",BastionMap.PlacedSiteCount==0);
            for(int i=0;i<5;i++)
            {
                Conquest.Send(1,0,i);
                yield return 75;
                Checkpoint("install-"+i,BastionMap.HasSite(i),Conquest.Status(1,P,i));
            }
            var site0=Conquest.Site(0);
            Conquest.Send(1,0,0);yield return 6;
            Checkpoint("duplicate-noop",site0==Conquest.Site(0));
        }
        Checkpoint("all-landmarks",BastionMap.PlacedSiteCount==5&&BastionMap.PlacedPostCount==34,
            $"{BastionMap.PlacedSiteCount} sites and {BastionMap.PlacedPostCount} posts");
        var posts=new HashSet<Vector2>();
        for(int f=0;f<34;f++)posts.Add(Conquest.Post(f));
        Checkpoint("unique-posts",posts.Count==34&&!posts.Contains(Vector2.Zero));
        if (Mode=="Reload")
        {
            Checkpoint("ledger-restored",Conquest.Count(P)==1&&Conquest.Rank(P,1)==1&&Conquest.Rank(P,0)==3&&Conquest.Won(25));
            Checkpoint("collection-restored",AtlasIndex.Complete(P,6,34)&&!P.HasItem(Conquest.Weapon(34))&&!AtlasIndex.Complete(P,6,35));
            yield break;
        }

        if (Mode is "World" or "UI")
        {
            ExportLibrary(recipes);
            Checkpoint("first-order-pending",!AtlasIndex.Complete(P,0,0));
            var bad=new List<string>();
            for(int t=0;t<AtlasIndex.Tabs;t++)
            {
                for(int i=0;i<AtlasIndex.Count(t);i++)
                {
                    var card=AtlasIndex.Card(P,t,i);
                    string[] fields=[card.Title,card.Kicker,card.Description,card.Objective,
                        ..card.Actions.Select(a=>a.Label),..card.Actions.Select(a=>a.Hint)];
                    if(fields.Any(v=>string.IsNullOrEmpty(v)||v.Contains("Mods.Warhammer40kMod.")||v.Contains("{0}")))
                        bad.Add($"{t}/{i} {string.Join(" / ",fields.Where(v=>string.IsNullOrEmpty(v)||v.Contains("Mods.Warhammer40kMod.")||v.Contains("{0}")))}");
                }
                int ix=t switch{1=>3,2=>27,3=>1,4=>5,5=>4,6=>50,_=>0};
                WarAtlas.Open(t,ix);
                yield return 18;
                Checkpoint("open-tab-"+t,WarAtlas.Visible);
                Still("tab-"+t);
                yield return 8;
            }
            WarAtlas.Close();
            Checkpoint("atlas-labels",bad.Count==0,string.Join("; ",bad));
            if (Mode=="UI")
            {
                for (int i=0;i<10;i++)
                {
                    WarAtlas.Open(i/5,i%5);
                    yield return 12;
                    Still("briefing-"+i);
                    yield return 7;
                }
                WarAtlas.Close();
                yield return 5;
                Conquest.Send(63,0,0);
                yield return 95;
                var landmark=Conquest.Site(0).ToTileCoordinates();
                bool seen=false;
                for(int i=-4;i<=4;i++)
                    for(int j=-6;j<=0;j++)
                        if(Main.Map[landmark.X+i,landmark.Y+j].Light>18) seen=true;
                Checkpoint("map-revealed",Main.mapEnabled && seen, $"map={Main.mapEnabled} seen={seen} pos={landmark}");
                Main.mapFullscreen=true;
                yield return 14;
                Main.mapFullscreenPos=Conquest.Site(0)/16f;
                Main.mapFullscreenScale=2.2f;
                yield return 20;
                Checkpoint("map-open",Main.mapFullscreen, $"scale={Main.mapFullscreenScale} center={Main.mapFullscreenPos}");
                Still("world-map");
                yield return 12;
                Main.mapFullscreen=false;
                yield break;
            }
        }

        if(Mode!="Inspect") for(int i=0;i<5;i++)
        {
            var pos=Conquest.Site(i);
            Conquest.Send(63,0,i);yield return 65;
            Checkpoint("site-"+i,Conquest.Near(P,i,235)&&!Collision.SolidCollision(P.position,P.width,P.height),
                $"{pos} actual={P.Bottom} bounds={BastionMap.Bounds(i)}");
            if (Mode=="World" && i==3)
            {
                Conquest.Send(5,0,0);
                yield return 6;
                Checkpoint("broodheart-gate",!Conquest.Busy&&!Conquest.Won(6)&&!BroodheartSystem.Instance.Active,Conquest.Status(5,P));
            }
            Still("landmark-"+i);
            yield return 15;
        }

        for(int f=Offset;f<Math.Min(34,Offset+Limit);f++)
        {
            Conquest.Send(63,1,f);
            yield return 72;
            Checkpoint("post-"+f,Conquest.At(P,f)&&!Collision.SolidCollision(P.position,P.width,P.height)&&HasAgent(f),
                $"{Conquest.Post(f)} actual={P.Bottom}, actor={HasAgent(f)}");
            if(!HasAgent(f) || f%6==0 || Mode=="Inspect")
            {
                var center=Conquest.Post(f).ToTileCoordinates();
                for(int dy=-7;dy<=12;dy++)
                {
                    var row=new List<string>();
                    for(int dx=-7;dx<=7;dx++)
                    {
                        Tile t=Main.tile[center.X+dx,center.Y+dy];
                        string cell=t.HasUnactuatedTile ? t.TileType+(Main.tileSolid[t.TileType]?"#":Main.tileSolidTop[t.TileType]?"=":"*") : ".";
                        if(t.LiquidAmount>0)cell+=$"w{t.LiquidType}/{t.LiquidAmount}";
                        row.Add(cell);
                    }
                    Log("tiles",new{f,dy,row});
                }
                Still("post-"+f);
                yield return 12;
            }
        }
        Conquest.Send(63,2);
        yield return 92;
        Checkpoint("return-trip",P.Distance(new Vector2(Main.spawnTileX*16,Main.spawnTileY*16))<500,P.Bottom.ToString());
        if(Mode!="World")yield break;
        // The journal must remember a collected craftable after it leaves the inventory.
        Gear(20,Conquest.Weapon(34));
        yield return 10;
        Gear(20,0);
        yield return 10;
        Checkpoint("retained-after-removal",AtlasIndex.Complete(P,6,34)&&!P.HasItem(Conquest.Weapon(34))&&!AtlasIndex.Complete(P,6,35));
        // World-save regression fixtures, separate from mission and trial runs.
        Checkpoint("no-skip",!Conquest.Advance(P,0,2));
        bool grant=Conquest.Advance(P,0,0)&&Conquest.Advance(P,0,1)&&Conquest.Advance(P,0,2)&&Conquest.Advance(P,1,0);
        Checkpoint("reward-once",grant&&!Conquest.Advance(P,0,2)&&Conquest.Count(P)==1);
        Conquest.Win(25,P.Center);
        yield return 70;
        WorldGen.SaveAndQuit(()=>Main.QueueMainThreadAction(()=>Complete()));
        yield return 1200;
        throw new InvalidOperationException("Fixture not saved");
    }
}
