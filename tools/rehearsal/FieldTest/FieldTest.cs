using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.Graphics;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Commands;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;
using Warhammer40kMod.Content.Items.Relics;
using Warhammer40kMod.Content.Items.Weapons;
using Warhammer40kMod.Content.NPCs.Chaos;
using Warhammer40kMod.Content.Projectiles;

namespace FieldTest;

// Standalone local diagnostic mod. No code in this folder enters the content mod.
public sealed class FieldTest : Mod { }

internal sealed class DrillCaller : CommandCaller
{
    public CommandType CommandType => CommandType.Chat;
    public Player Player => Main.LocalPlayer;
    public void Reply(string message, Color color = default) => Main.NewText(message,color);
}

public sealed partial class Lab : ModSystem
{
    internal static Lab Current;
    internal bool Running => folder != null && entered && !Main.gameMenu && !done &&
        Main.netMode==NetmodeID.SinglePlayer && Main.LocalPlayer.active;
    private string folder, worldPath, still;
    private bool selected, entered, done;
    private const int StartingTick=90;
    private int menuTicks, ticks;
    private int round => (ticks - StartingTick) / 130;
    private int frame => (ticks - StartingTick) % 130;
    private Vector2 origin, camera;
    private static Player Pilot => Main.LocalPlayer;
    private static ProvingGround Range => ModContent.GetInstance<ProvingGround>();
    private readonly string[] commands = ["straight", "duel", "reset", "reset", "pink", "duel"];
    private readonly HashSet<int> victims = new();
    private int basics, charged, shards, children, parentHits, bursts;
    private float heat;
    private bool pinkWasAlive;
    private (int type, int stack, int prefix)[] inventory;
    private Projectile marker;
    private int markerId;
    private static (int,int,int) ItemState(Item item) => (item.type,item.stack,item.prefix);
    private Item plasma;
    private NPC unrelated;
    private readonly DrillCaller caller = new();

    public override void Load()
    {
        if (Main.dedServ) return;
        string data = Environment.GetEnvironmentVariable("TERRA_TEST_DIR");
        string token = Environment.GetEnvironmentVariable("TERRA_TEST_KEY");
        if (string.IsNullOrEmpty(data) || token?.Length != 40) return;
        var dir = new DirectoryInfo(data);
        if (!dir.Name.StartsWith("rehearsal-",StringComparison.Ordinal) || dir.Parent?.Name!="obj" ||
            dir.LinkTarget!=null || new DirectoryInfo(Main.SavePath).LinkTarget!=null ||
            Path.GetFullPath(Main.SavePath)!=Path.Combine(dir.FullName,"save")) return;
        string ticket = Path.Combine(dir.FullName,"ticket");
        if (!File.Exists(ticket) || File.ReadAllText(ticket)!=token) return;
        worldPath = Path.Combine(Main.SavePath,"Worlds","Emberline.wld");
        if (!File.Exists(worldPath) || new FileInfo(worldPath).LinkTarget!=null) return;
        folder=dir.FullName;
        Current=this;
        Main.OnPostDraw+=Drawn;
        Record("ready",new { version=ModLoader.GetMod("Warhammer40kMod").Version.ToString() });
    }

    public override void Unload()
    {
        if (folder!=null) Main.OnPostDraw-=Drawn;
        Current=null;
    }

    private void Record(string kind, object payload)
    {
        var row=new { ticks, round, frame, kind, payload };
        File.AppendAllText(Path.Combine(folder,"events.jsonl"),JsonSerializer.Serialize(row)+"\n");
    }

    private void Finish(bool passed, string reason)
    {
        if(done)return;
        done=true;
        File.WriteAllText(Path.Combine(folder,"result.json"),JsonSerializer.Serialize(new {passed,reason,ticks}));
        Main.instance.Exit();
    }

    private static void Require(bool ok, string reason)
    {
        if(!ok)throw new InvalidOperationException(reason);
    }

    private void Launch()
    {
        selected=true;
        Require(Terraria.Social.SocialAPI.Cloud?.EnabledByDefault!=true,"A local character is required");
        var player=new Player {name="Relay",difficulty=0};
        var starter=PlayerLoader.GetStartingItems(player,new Item[]{new(ItemID.CopperShortsword),
            new(ItemID.CopperPickaxe),new(ItemID.CopperAxe)},false);
        PlayerLoader.SetStartInventory(player,starter);
        PlayerFileData file=PlayerFileData.CreateAndSave(player);
        Require(!file.IsCloudSave&&file.Path.StartsWith(Main.SavePath+Path.DirectorySeparatorChar,StringComparison.Ordinal),
            "Unexpected player location");
        // Use the same load path as the player selection menu, including saved powers.
        Player.GetFileData(file.Path,false).SetAsActive();
        var world=WorldFile.GetAllMetadata(worldPath,false);
        Require(world!=null && !world.IsCloudSave && world.Name=="Emberline","Unexpected world");
        world.SetAsActive();
        Record("selected",new {name=world.Name,starter=player.HasItem(ModContent.ItemType<FieldManual>())});
        Main.menuMode=10;
        WorldGen.playWorld();
    }

    private void Drawn(GameTime time)
    {
        if(done)return;
        try
        {
            if(!selected && Main.gameMenu)
            {
                if(++menuTicks%300==0)Record("menu",new { mode=Main.menuMode });
                if(Main.menuMode==0 && menuTicks>5) Launch();
                return;
            }
            // Keep only this generated, ticketed sandbox ticking when a different
            // window takes focus. No OS input, activation, or display setting changes.
            if(Running && !Main.instance.IsActive)
                typeof(Game).GetProperty("IsActive")?.SetValue(Main.instance,true);
            if(Running && bench>0) Sample?.OnDraw(bench);
            if(!Running || still==null) return;
            var device=Main.instance.GraphicsDevice;
            int w=device.PresentationParameters.BackBufferWidth;
            int h=device.PresentationParameters.BackBufferHeight;
            var rgba=new Color[w*h];
            device.GetBackBufferData(rgba);
            using var texture=new Texture2D(device,w,h);
            texture.SetData(rgba);
            using var f=File.Create(Path.Combine(folder,still+".png"));
            texture.SaveAsPng(f,w,h);
            still=null;
        }
        catch(Exception e){Finish(false,e.ToString());}
    }

    public override void OnWorldLoad()
    {
        if(!selected || Main.netMode!=NetmodeID.SinglePlayer || Main.ActiveWorldFileData.Path!=worldPath)return;
        Main.autoSave=false;
        entered=true;
    }

    private void InspectContent()
    {
        var mod=ModLoader.GetMod("Warhammer40kMod");
        var items=mod.GetContent<ModItem>().ToArray();
        var npcs=mod.GetContent<ModNPC>().ToArray();
        var recipes=Main.recipe.Take(Recipe.numRecipes)
            .Where(r=>r.createItem.ModItem?.Mod==mod && !r.Disabled).ToList();
        var recipesFor=recipes.Select(r=>r.createItem.type).ToHashSet();
        var found=items.Where(i=>recipesFor.Contains(i.Type)).Select(i=>i.Name).Order().ToArray();
        var loot=items.Where(i=>!recipesFor.Contains(i.Type)).Select(i=>i.Name).Order().ToArray();
        var bosses=npcs.Where(n=>n.NPC.boss).Select(n=>n.Name).Order().ToArray();
        var raw=items.Select(i=>i.DisplayName.Value).Concat(npcs.Select(n=>n.DisplayName.Value));
        Record("registry",new {items=items.Length,npcs=npcs.Length,recipes=recipes.Count,bosses,found,loot});
        Require(raw.All(t=>!string.IsNullOrWhiteSpace(t)&&!t.StartsWith("Mods.")), "Untranslated item or NPC");
        Require(items.Length==63 && npcs.Length==26 && bosses.Length==6 && recipes.Count==50 && found.Length==43 &&
            found.Contains("OathGlaive") && loot.Contains("BroodMortar") && loot.Contains("VigilPrism") &&
            recipes.Single(r=>r.createItem.ModItem.Name=="OathGlaive").Conditions.Count==1 &&
            found.Contains("OverchargeCore") && found.Contains("TerminatorHelmet") &&
            found.Contains("VictoryStandard"),"Missing content or enabled recipe");
        Catalog(items,npcs,recipes);
    }

    private void Setup()
    {
        InspectContent();
        Require(Pilot.name=="Relay" && Pilot.HasItem(ModContent.ItemType<FieldManual>()),"Missing starter manual");
        // A separate stretch of terrain keeps the town Guide out of the line of fire.
        int x=Main.spawnTileX+142, y=(int)Main.worldSurface-32;
        Require(WorldGen.InWorld(x,y,100),"Unsafe field");
        origin=new Vector2(x*16+8,y*16);
        camera=origin+new Vector2(175,-108);
        Main.dayTime=true; Main.time=49500; Main.raining=false; Main.mapStyle=0;
        Main.GameZoomTarget=1; Main.hideUI=false;
        for(int i=x-76;i<=x+76;i++)
        for(int j=y-52;j<=y+2;j++)
        {
            Tile t=Main.tile[i,j];
            t.ClearEverything();
            if(j>=y){t.HasTile=true;t.TileType=(ushort)(j==y?TileID.Grass:TileID.Dirt);}
        }
        for(int i=x-75;i<=x+75;i++)WorldGen.SquareTileFrame(i,y);
        Cabin(x,y);
        WorldGen.PlaceTile(x-2,y-1,TileID.Torches,true,true);
        Require(Main.tile[x-2,y-1].HasTile && Main.tile[x-2,y-1].TileType==TileID.Torches,"Missing aiming lamp");
        Pilot.Bottom=origin;Pilot.fallStart=y;Pilot.velocity=Vector2.Zero;
        Pilot.selectedItem=0;
        plasma=Pilot.inventory[0]=new Item(ModContent.ItemType<PlasmaGun>());
        for(int i=0;i<3;i++)
            Pilot.armor[i]=new Item(ModContent.Find<ModItem>("Warhammer40kMod/Astartes"+
                new[]{"Helmet","Breastplate","Greaves"}[i]).Type);
        inventory=Pilot.inventory.Select(ItemState).ToArray();
        // Same kind as our targets but spawned independently, with no test tag.
        // A seasonal critter can change type during the test.
        int slot=NPC.NewNPC(new EntitySource_SpawnNPC(),x*16-482,y*16,ModContent.NPCType<TzeentchBlueHorror>());
        Require(slot<Main.maxNPCs,"Missing control NPC");
        unrelated=Main.npc[slot];
        unrelated.dontTakeDamage=true;
        int bolt=Projectile.NewProjectile(Pilot.GetSource_Misc("qa_marker"),origin-new Vector2(295,12),
            Vector2.Zero,ProjectileID.Glowstick,0,0,Pilot.whoAmI);
        Require(bolt<Main.maxProjectiles,"No room for the control glowstick");
        marker=Main.projectile[bolt];
        marker.timeLeft=3600;
        markerId=marker.identity;
        Record("arena",new {x,y,light=x-2,width=Main.screenWidth,height=Main.screenHeight});
    }

    // This is the only building in the generated fixture. The playable mod
    // never places a structure or edits a participant's terrain.
    private static void Cabin(int x,int y)
    {
        int left=x-21,right=x-6;
        for(int i=left;i<=right;i++)
        {
            for(int j=y-7;j<y;j++)
            {
                Tile t=Main.tile[i,j];
                t.WallType=(ushort)(i>=x-16 && i<=x-12 && j>=y-6 && j<=y-4 ? WallID.Glass : WallID.Wood);
                if(i==left || i==right && j<y-3)t.ResetToType(TileID.WoodBlock);
            }
            Main.tile[i,y].ResetToType(TileID.WoodBlock);
        }
        for(int n=0;n<=4;n++)
            for(int i=left-2+n*2;i<=right+2-n*2;i++)
                Main.tile[i,y-8-n].ResetToType((ushort)(n==0?TileID.WoodBlock:TileID.BorealWood));
        for(int i=left-3;i<=right+3;i++)
            for(int j=y-13;j<=y+1;j++)
            {
                WorldGen.SquareTileFrame(i,j);
                WorldGen.SquareWallFrame(i,j);
            }
        WorldGen.PlaceTile(x-14,y-1,TileID.WorkBenches,true,true);
        WorldGen.PlaceTile(x-14,y-4,TileID.Torches,true,true);
        WorldGen.PlaceTile(x-19,y-4,TileID.Torches,true,true);
        WorldGen.PlaceTile(x-9,y-4,TileID.Torches,true,true);
        WorldGen.PlaceTile(x-18,y-1,TileID.Chairs,true,true);
    }

    internal bool IsControl(NPC npc) => Running && ReferenceEquals(npc,unrelated);
    private bool IsTarget(NPC n) => n.active && !IsControl(n) &&
        n.ModNPC is (TzeentchBlueHorror or TzeentchPinkHorror);

    private void Command(string verb)
    {
        ModLoader.GetMod("Warhammer40kMod").GetContent<WarhammerCommand>().Single()
            .Action(caller,"/wh40k "+verb,verb.Split(' '));
    }
    private void StartRound()
    {
        if(round>0)Pilot.Bottom+=new Vector2(30,0);
        basics=charged=shards=children=parentHits=bursts=0;
        victims.Clear();
        heat=0;
        pinkWasAlive=false;
        Command(commands[round]);
        int count=Main.npc.Count(IsTarget);
        float before=Pilot.GetModPlayer<WarhammerPlayer>().PlasmaHeat;
        Record("reset",new {command=commands[round],anchor=new[]{Pilot.Bottom.X,Pilot.Bottom.Y},
            aim=new[]{Range.Sight.X,Range.Sight.Y},camera=new[]{camera.X,camera.Y},before,count});
        Require(Range.Waiting && Pilot.Bottom==origin && before==0 && count==(round==4?1:2),"Bad reset");
    }

    public override void PreUpdatePlayers()
    {
        if(!Running)return;
        try
        {
            if(++ticks==8)Setup();
            if(ticks==15)
                Pilot.selectedItem=Array.FindIndex(Pilot.inventory,i=>i.ModItem is FieldManual);
            if(ticks is 37 or 53)
            {
                var page=ModContent.GetInstance<ManualSystem>();
                bool visible=(bool)typeof(ManualSystem).GetProperty("Open",
                    System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(page);
                Record("manual",new {visible});
                Require(visible==(ticks==37),"Manual toggle failed");
                if(visible)still="field-manual";
            }
            if(ticks==44)Command("guide");
            if(ticks==54)Pilot.selectedItem=0;
            if(ticks<StartingTick)return;
            if(bench>0){Stress();return;}
            if(round>=commands.Length)
            {
                Command("stop");
                Require(ReferenceEquals(Pilot.HeldItem,plasma) && Pilot.inventory.Select(ItemState).SequenceEqual(inventory),
                    "The drill changed the inventory");
                Record("remaining",new {unrelated.active,unrelated.type,targets=Main.npc.Count(IsTarget),Range.Trial});
                Require(unrelated.active && unrelated.ModNPC is TzeentchBlueHorror && Range.Trial==0 &&
                    !Main.npc.Any(IsTarget),
                    "Scoped cleanup failed");
                Require(!Main.projectile.Any(p=>p.active&&p.ModProjectile is PlasmaBoltProjectile),"Stray plasma");
                Require(marker.active && marker.identity==markerId && marker.type==ProjectileID.Glowstick,
                    "Unrelated glowstick was cleared");
                Record("cleanup",new {otherNpc=unrelated.active,otherShot=marker.active,held=Pilot.HeldItem.Name});
                if(Environment.GetEnvironmentVariable("TERRA_TEST_STRESS")=="1")bench=1;
                else Finish(true,EndOfRange);
                return;
            }
            if(frame==0)StartRound();
            if(frame==37 && round!=4)heat=Pilot.GetModPlayer<WarhammerPlayer>().PlasmaHeat;
            if(round is 0 or 1 or 4 && frame is 12 or 37 or 58 or 86)still=$"round-{round}-{frame}";
            if(frame==114)
            {
                Record("check",new {heat,basics,charged,shards,parentHits,children,distinct=victims.Count});
                if(round==0)Require(charged==1 && shards==0 && heat==34 && parentHits==0,"Straight control");
                if(round is 1 or 2 or 3)Require(charged==1 && shards==2 && victims.Count==2 && bursts==2 &&
                    parentHits==0 && heat==34,"Paired hit");
                if(round==4)Require(pinkWasAlive && children==2 && basics==1 && charged==1,"Pink split");
                if(round==5)Require(basics==1 && charged==0 && shards==0 && heat==14,"Primary fire");
            }
        }
        catch(Exception e){Finish(false,e.ToString());}
    }

    internal void Input(Player player)
    {
        if(!Running || player.whoAmI!=Main.myPlayer)return;
        if(ticks<StartingTick)
        {
            player.controlUseItem=ticks==19;
            if(!player.controlUseItem)player.releaseUseItem=true;
            return;
        }
        if(bench>0){Drive();return;}
        if(round>=commands.Length)return;
        bool alternate=round!=5 && (round!=4||frame==48);
        bool fire=round==4?frame is 16 or 48:frame==20;
        var cursor=Range.Sight-Main.screenPosition;
        Main.mouseX=(int)cursor.X;Main.mouseY=(int)cursor.Y;
        if(fire)Record("trigger",new {focus=Main.hasFocus,active=Main.instance.IsActive,
            held=player.HeldItem.ModItem?.Name,player.itemTime,player.itemAnimation,player.noItems,
            player.releaseUseItem,player.mouseInterface,player.selectedItem,alternate});
        player.controlUseItem=fire;
        player.controlUseTile=Main.mouseRight=fire&&alternate;
        if(fire&&alternate&&player.itemAnimation==0)player.altFunctionUse=1;
        if(!fire){player.releaseUseItem=true;Main.mouseRightRelease=true;}
    }

    public override void ModifyScreenPosition()
    {
        if(Running && ticks>=8) Main.screenPosition=camera-new Vector2(Main.screenWidth/2,Main.screenHeight/2);
    }

    public override void ModifyTransformMatrix(ref SpriteViewMatrix matrix)
    {
        if(Running)matrix.Zoom=Vector2.One;
    }

    internal void Fired(Projectile p)
    {
        if(!Running)return;
        if(bench>0)
        {
            if(p.ModProjectile is CannonShell)shells++;
            if(p.ModProjectile is SupportRocket)rockets++;
            return;
        }
        if(p.ModProjectile is not PlasmaBoltProjectile)return;
        switch((int)p.ai[0]) { case 0:basics++;break; case 1:charged++;break; case 2:shards++;break; }
        Record("shot",new { id=p.identity,mode=p.ai[0],target=p.ai[1]-1 });
    }
    internal void Hit(Projectile p,NPC n,int dealt)
    {
        if(!Running || p.ModProjectile is not PlasmaBoltProjectile)return;
        if(p.ai[0]==2){bursts++;victims.Add(n.whoAmI);}else parentHits++;
        Record("hit",new { mode=p.ai[0],target=n.whoAmI,dealt,life=n.life });
    }
    internal void Appeared(NPC npc,IEntitySource source)
    {
        if(!Running||bench>0||npc.ModNPC is not (TzeentchPinkHorror or TzeentchBlueHorror))return;
        if(npc.ModNPC is TzeentchPinkHorror && npc.life==npc.lifeMax)pinkWasAlive=true;
        bool child=source is EntitySource_Parent {Entity: NPC {ModNPC:TzeentchPinkHorror}};
        if(child)children++;
        Record("spawn",new {who=npc.whoAmI,type=npc.ModNPC.Name,life=npc.life,child});
    }
}

public sealed class Controls : ModPlayer
{
    public override void SetControls() => Lab.Current?.Input(Player);
}
public sealed class Tracker : GlobalProjectile
{
    public override void OnSpawn(Projectile p,IEntitySource source) => Lab.Current?.Fired(p);
    public override void OnHitNPC(Projectile p,NPC n,NPC.HitInfo hit,int dealt) => Lab.Current?.Hit(p,n,dealt);
}
public sealed class Actors : GlobalNPC
{
    public override void OnSpawn(NPC npc,IEntitySource source) => Lab.Current?.Appeared(npc,source);
    public override bool PreAI(NPC npc)
    {
        if(Lab.Current?.IsControl(npc)!=true)return true;
        npc.velocity=Vector2.Zero;
        npc.timeLeft=600;
        return false;
    }
}
