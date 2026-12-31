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
using Terraria.UI;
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
    private string folder, worldPath;
    private bool selected, entered, done;
    private Vector2 camOffset=new(-76,-118);
    private int menuTicks, ticks;
    private Vector2 origin, camera;
    private static Player Pilot => Main.LocalPlayer;
    private static ProvingGround Range => ModContent.GetInstance<ProvingGround>();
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
        if(Armaments||Finale)On_Main.DrawNPCs+=Backdrop;
        Record("ready",new { version=ModLoader.GetMod("Warhammer40kMod").Version.ToString() });
    }

    public override void Unload()
    {
        if (folder!=null&&!Main.dedServ){
            Main.OnPostDraw-=Drawn;
            if(Armaments||Finale)On_Main.DrawNPCs-=Backdrop;
        }
        Current=null;
    }

    private void Record(string kind, object payload)
    {
        var row=new {ticks,kind,payload};
        File.AppendAllText(Path.Combine(folder,"events.jsonl"),JsonSerializer.Serialize(row)+"\n");
    }

    private void Finish(bool passed, string reason)
    {
        if(done)return;
        Roll();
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
            if(Running) Expose();
        }
        catch(Exception e){Finish(false,e.ToString());}
    }

    public override void OnWorldLoad()
    {
        if(!selected || Main.netMode!=NetmodeID.SinglePlayer || Main.ActiveWorldFileData.Path!=worldPath)return;
        Main.autoSave=false;
        entered=true;
    }

    private void Command(string verb)
    {
        ModLoader.GetMod("Warhammer40kMod").GetContent<WarhammerCommand>().Single()
            .Action(caller,"/wh40k "+verb,verb.Split(' '));
    }
    private string take = Environment.GetEnvironmentVariable("TERRA_TAKE");
    private FileStream output;
    private StreamWriter stamps;
    private Color[] raster;
    private int captured,previous=-1,gaps;

    private readonly int lastTake=int.Parse(Environment.GetEnvironmentVariable("MOVIE_LAST")??"1500");
    private readonly int firstTake=int.Parse(Environment.GetEnvironmentVariable("MOVIE_FIRST")??"65");
    private void Expose()
    {
        if((ticks-firstTake)%int.Parse(Environment.GetEnvironmentVariable("STRIDE")??"1")!=0)return;
        if(ticks<firstTake || previous==ticks || ticks>lastTake)return;
        var g=Main.instance.GraphicsDevice;
        int w=g.PresentationParameters.BackBufferWidth, h=g.PresentationParameters.BackBufferHeight;
        if(output==null)
        {
            output=new FileStream(Path.Combine(folder,"shot.rgba"),FileMode.CreateNew,FileAccess.Write,FileShare.Read,65536);
            stamps=new StreamWriter(Path.Combine(folder,"frames.txt"));
            raster=new Color[w*h];
            Record("screen",new {w,h,Main.screenWidth,Main.screenHeight,Main.FrameSkipMode,Main.instance.IsFixedTimeStep});
            stamps.WriteLine(w+" "+h);
        }
        CheckStage();
        g.GetBackBufferData(raster);
        output.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(raster.AsSpan()));
        stamps.WriteLine(ticks);
        if(previous!=-1 && ticks!=previous+1)gaps+=ticks-previous-1;
        previous=ticks;
        captured++;
        if(captured%60==0)stamps.Flush();
    }

    private void Roll()
    {
        if(output==null)return;
        output.Flush(); output.Dispose();
        stamps.Flush();stamps.Dispose();
        output=null;
        Record("end",new {captured,gaps,previous});
    }

    private void Cast(string key,float delta, int elevation=0)
    {
        int id=ModContent.Find<ModNPC>("Warhammer40kMod/"+key).Type;
        NPC.NewNPC(new EntitySource_Misc("wh40k_spawn"),(int)(origin.X+delta),(int)origin.Y-3-elevation,id);
    }



    public override void PreUpdatePlayers()
    {
        if(!Running)return;
        try
        {
            ++ticks;
            if(ticks==8){if(Finale)BuildFinale();else if(Swarm)BuildHive();else if(Armaments)BuildBastion();else Setup();}
            if(ticks<9)return;
            if(ticks==lastTake+1){Roll();Finish(true,"Saved local game frames");return;}
            if(Finale) FinaleTake(); else if(Swarm) Invade(); else if(Armaments) Rehearse(); else RunTake();
        }
        catch(Exception e){Finish(false,e.ToString());}
    }
    internal void Input(Player player)
    {
        if(!Running || player.whoAmI!=Main.myPlayer || ticks<9)return;
        try { if(Finale) FinaleInput(player); else if(Swarm) Repel(player); else if(Armaments) Volley(player); else Cue(player); } catch(Exception e){Finish(false,e.ToString());}
    }

    private bool layersRecorded;
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!Running) return;
        if (!layersRecorded)
        {
            Record("layers",layers.Select(x=>x.Name).ToArray());
            layersRecorded=true;
        }
        layers.RemoveAll(x=>!x.Name.Contains("Interface Logic"));
    }
    public override void ModifyScreenPosition()
    {
        if(!Running||ticks<8)return;
        camera=origin+camOffset;
        Main.screenPosition=camera-new Vector2(Main.screenWidth/2,Main.screenHeight/2);
    }

    public override void ModifyTransformMatrix(ref SpriteViewMatrix matrix)
    {
        if(Running)matrix.Zoom=Vector2.One*zoom;
    }

    internal void Fired(Projectile p)
    {
        if(Running && p.ModProjectile?.Mod.Name=="Warhammer40kMod")
        {
            if(Finale) FinaleShot(p);
            if(Swarm && Frame>=1424 && p.ModProjectile.Name=="SupportPulse"){blasts.Add((Frame,p.Center));kick=7;}
            if(Armaments && p.ModProjectile.Name=="ThunderImpact"){arc=Frame;strikeAt=p.Center;}
            if(Armaments && p.ModProjectile.Name=="DoctrineShockwaveProj"){nova=Frame;halo=p.Center;kick=6;}
            Record("shot",new{x=p.Center.X-origin.X,y=p.Center.Y-origin.Y,kind=p.ModProjectile.Name,p.identity,mode=p.ai[0],target=p.ai[1]-1,lockId=p.ai[2]-2});
        }
    }
    internal void Hit(Projectile p,NPC n,int dealt)
    {
        if(Running && p.ModProjectile?.Mod.Name=="Warhammer40kMod")
        {
            if(Armaments||Finale) Impact(p,n);if(p.ModProjectile.Name=="SupportPulse")ScoreHit(n);
            if(Swarm) ShellImpact(p,n);
            Record("hit",new{x=n.Center.X-origin.X,y=n.Center.Y-origin.Y,kind=p.ModProjectile.Name,p.identity,mode=p.ai[0],n.whoAmI,n.life,dealt,heat=Pilot.GetModPlayer<WarhammerPlayer>().PlasmaHeat});
        }
    }
    internal void Appeared(NPC n,IEntitySource source)
    {
        if(Running && n.ModNPC?.Mod.Name=="Warhammer40kMod")
            Record("spawn",new {n.whoAmI,kind=n.ModNPC.Name,n.life,x=n.Center.X-origin.X,y=n.Center.Y-origin.Y});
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
    public override void PostAI(NPC npc) => Lab.Current?.LimitTravel(npc);
    public override bool PreAI(NPC npc) => Lab.Current?.Evacuating(npc)!=true;
    public override void EditSpawnRate(Player player,ref int spawnRate,ref int maxSpawns){
        if(Lab.Current!=null){spawnRate=999999;maxSpawns=0;}
    }
    public override void OnKill(NPC npc) => Lab.Current?.Fallen(npc);
    public override void OnSpawn(NPC npc,IEntitySource source) => Lab.Current?.Appeared(npc,source);
}