using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.Localization;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;

namespace AtlasCheck;

public sealed class AtlasCheck : Mod { }

// This fixture can boot only with an ephemeral job token, under obj/atlascheck-*/save.
// The distributed mod has no references to this test assembly.
public sealed partial class Check : ModSystem
{
    private string _root;
    private bool _started,_ended,_entered;
    private int _menuFrames,_wait,_ticksDrawn;
    private IEnumerator<int> _runner;
    private readonly List<object> _observations=new();
    private readonly Queue<string> _captures=new();
    private readonly HashSet<string> _names=new();
    private readonly List<string> _failed=new();
    private readonly List<double> _frameTimes=new();
    private readonly Stopwatch _clock=new();
    private double _previous;
    internal static bool Running;
    internal static bool NaturalDamage;
    private static Player P=>Main.LocalPlayer;
    private string Mode;
    private int Tick,Offset,Limit;
    private static string Env(string name)=>Environment.GetEnvironmentVariable("ASCENSION_"+name);

    public override void Load()
    {
        if(Main.dedServ || Env("JOB")==null || Env("TOKEN") is not { Length:40 } ticket) return;
        var folder=new DirectoryInfo(Env("JOB"));
        if(!folder.Name.StartsWith("atlascheck-",StringComparison.Ordinal)||folder.Parent?.Name!="obj"||folder.LinkTarget!=null||
           new DirectoryInfo(Main.SavePath).LinkTarget!=null||
           Path.TrimEndingDirectorySeparator(Path.GetFullPath(Main.SavePath))!=Path.Combine(folder.FullName,"save")||
           File.ReadAllText(Path.Combine(folder.FullName,"ticket")).Trim()!=ticket)return;
        _root=folder.FullName;
        Directory.CreateDirectory(Path.Combine(_root,"stills"));
        Mode=Env("MODE")??"World";
        Offset=int.TryParse(Env("OFFSET"),out int first)?first:0;
        Limit=int.TryParse(Env("LIMIT"),out int limit)?limit:120;
        Main.OnPostDraw+=Frame;
        Log("load",new{Mode,Offset,Limit,lang=Language.ActiveCulture.Name, version=ModLoader.GetMod("Warhammer40kMod").Version.ToString()});
    }
    public override void Unload()
    {
        if (_root!=null) Main.OnPostDraw-=Frame;
        Running=false;
        _runner?.Dispose();
    }

    private void Log(string name,object details)
    {
        if (_root==null)return;
        File.AppendAllText(Path.Combine(_root,"events.jsonl"),JsonSerializer.Serialize(new {Tick,name,details},
            new JsonSerializerOptions { IncludeFields=true, MaxDepth=20, NumberHandling=System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals })+"\n");
    }
    private void Checkpoint(string name,bool pass,string detail="")
    {
        if (!pass)_failed.Add(name);
        _observations.Add(new{name,pass,detail});
        Log(pass?"pass":"fail",new{name,detail});
    }
    private void Still(string name)
    {
        if (string.IsNullOrEmpty(name)||Env("STILLS")=="0")return;
        name=new string(name.Select(c=>char.IsLetterOrDigit(c)||c=='-'?c:'_').ToArray());
        if(_names.Add(name))_captures.Enqueue(name);
    }
    private void Capture(string name)
    {
        GraphicsDevice g=Main.instance.GraphicsDevice;
        int w=g.PresentationParameters.BackBufferWidth,h=g.PresentationParameters.BackBufferHeight;
        var rgba=new Color[w*h];
        g.GetBackBufferData(rgba);
        using var t=new Texture2D(g,w,h);
        t.SetData(rgba);
        using var stream=File.Create(Path.Combine(_root,"stills",name+".png"));
        t.SaveAsPng(stream,w,h);
        Log("still",new{name,w,h});
    }

    private void Complete(Exception problem=null)
    {
        if (_ended) return;
        _ended=true;
        Running=false;
        if (problem!=null)Checkpoint("exception",false,problem.ToString());
        _frameTimes.Sort();
        var result=new { pass=_observations.Count>0&&_failed.Count==0,Mode,Tick,checks=_observations,failed=_failed,
            stills=_names,frames=_ticksDrawn,wall=_clock.Elapsed.TotalSeconds,
            medianMs=_frameTimes.Count>0?_frameTimes[_frameTimes.Count/2]:0,
            p95Ms=_frameTimes.Count>0?_frameTimes[_frameTimes.Count*95/100]:0,
            aids=Mode=="Survival"
                ? "Equipment, starter stats, arena and progression fixture, scripted movement, no natural hostile spawns. Normal damage and death, no automatic resource restoration during combat."
                : "Disposable characters, controlled movement and strikes, restored life/mana, no natural hostile spawns. Scenario-specific setup is in each test." };
        FrameFinish();
        File.WriteAllText(Path.Combine(_root,"result.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));
        Main.instance.Exit();
    }
    private void Frame(GameTime time)
    {
        if(_ended)return;
        try
        {
            if (!_started && Main.gameMenu && ++_menuFrames>7 && Main.menuMode==0)
            {
                string path=Main.SavePath;
                var p=Player.GetFileData(Path.Combine(path,"Players","Vanguard.plr"),false);
                var w=WorldFile.GetAllMetadata(Path.Combine(path,"Worlds","WrathField.wld"),false);
                if(p==null||p.IsCloudSave||w==null||w.IsCloudSave||w.Name!="WrathField"||p.Name!="Vanguard")
                    throw new InvalidOperationException("Expected isolated WrathField and Vanguard");
                p.SetAsActive();
                w.SetAsActive();
                _started=true;
                Main.menuMode=10;
                WorldGen.playWorld();
            }
            if(!_entered || Main.gameMenu || Main.netMode!=NetmodeID.SinglePlayer)return;
            if (!Main.instance.IsActive)typeof(Game).GetProperty("IsActive")?.SetValue(Main.instance,true);
            _ticksDrawn++;
            double ms=_clock.Elapsed.TotalMilliseconds;
            if (_ticksDrawn>=75 && _captures.Count==0 && _previous>0)_frameTimes.Add(ms-_previous);
            _previous=ms;
            FrameDraw();
            if (_captures.Count>0) { Capture(_captures.Dequeue()); _previous=0; }
        }
        catch(Exception e){Complete(e);}
    }

    public override void OnWorldLoad()
    {
        if(_root==null||Main.netMode!=NetmodeID.SinglePlayer)return;
        Main.autoSave=false;
        _entered=true;
        _clock.Start();
        FrameInit();
        Log("world",new{Main.worldName,Main.maxTilesX,Main.maxTilesY});
    }
    public override void PreUpdatePlayers()
    {
        if (!_entered || !_started || _ended || Main.gameMenu || Main.netMode!=NetmodeID.SinglePlayer || !P.active)return;
        try
        {
            NaturalDamage=Mode=="Survival";
            Running=true;
            // Keep the isolated firing experiment reproducible when the foreground
            // window picks up a codex/atlas key during scripted combat. Leave all
            // menu and keybinding tests untouched and record any intervention.
            if (Mode is "Loadout" or "Survival")
            {
                var codex=ModContent.GetInstance<Warhammer40kMod.Common.Doctrines.DoctrineUISystem>();
                if (codex?.Open==true || WarAtlas.Visible || Main.playerInventory || Main.mapFullscreen)
                {
                    Log("loadout_close_panel",new {codex=codex?.Open,atlas=WarAtlas.Visible,inventory=Main.playerInventory,map=Main.mapFullscreen});
                    if(codex?.Open==true)codex.Close();
                    if(WarAtlas.Visible)WarAtlas.Close();
                    Main.playerInventory=false;
                    Main.mapFullscreen=false;
                }
            }
            // Player.ResetEffects reconstructs max life/mana from consumed items.
            // The gear audit deliberately takes its own unmodified baseline.
            if (Tick==0 && Mode!="Arms")
            {
                P.ConsumedManaCrystals=9;
                P.ConsumedLifeCrystals=15;
                P.ConsumedLifeFruit=20;
                Log("stats_fixture",new {manaCrystals=9, lifeCrystals=15, lifeFruit=20});
            }
            if (!NaturalDamage || Tick==0)
            {
                P.statLife=P.statLifeMax=500;
                P.statMana=P.statManaMax=200;
            }
            if (!NaturalDamage) P.noFallDmg=true;
            Tick++;
            FrameUpdate();
            if(Tick%600==0)Log("heartbeat",new{Tick,combat=Conquest.NewBattle,x=P.Center.X,y=P.Center.Y});
            if(Tick<60)return;
            if(_runner==null)
            {
                Checkpoint("clean",Conquest.Clean(P));
                Main.dayTime=true;Main.time=27000;Main.raining=false;Main.rainTime=0;
                Main.autoPause=false;
                Main.autoSave=false;
                Main.chatMonitor?.Clear();
                _runner=Choose().GetEnumerator();
            }
            if (--_wait>0)return;
            if(!_runner.MoveNext())
            {
                if(_captures.Count==0)Complete();
                return;
            }
            if (Mode is "Loadout" or "Survival") CheckFiringInput();
            _wait=Math.Max(1,_runner.Current);
        }
        catch(Exception e){Complete(e);}
    }
    private IEnumerable<int> Choose()=>Mode switch
    {
        "Upgrade" or "Revisit"=>TestUpgrade(), "Collision"=>TestCollision(), "Clash"=>TestClash(), "HudAim"=>TestHudAim(),
        "Practice"=>TestPractice(),"Orders"=>TestOrders(),"Loadout" or "Survival"=>TestLoadout(), "Veterans"=>TestVeterans(), "Arms"=>TestArms(), "Trials"=>TestTrials(),"Envoys"=>TestEnvoys(),
        "Champions"=>TestChampions(),"Divine"=>TestDivine(),"Convoy"=>TestConvoy(),
        "Events"=>TestEvents(),"Sites"=>TestSites(),"Growth"=>TestGrowth(),
        "World" or "Retrofit" or "UI" or "Reload" or "Inspect"=>TestWorld(),
        _=>throw new ArgumentException(Mode)
    };
    private int _idleFire, _releaseTicks, _retries;
    private void CheckFiringInput()
    {
        if (!LoadoutLabRuntime.Active) return;
        if (_releaseTicks>0)
        {
            --_releaseTicks;
            LoadoutLabRuntime.SetNeutral();
            return;
        }
        // A held input can be suppressed until the next key-up after focus or
        // UI changes. Feed a genuine release, never force an attack or cooldown.
        if (LoadoutLabRuntime.FireMode == LoadoutFireMode.Neutral || P.itemAnimation>0 || P.itemTime>0)
        {
            _idleFire=0;
            return;
        }
        if (++_idleFire<90) return;
        _idleFire=0;
        ++_retries;
        Log("loadout_release_retry", new {
            attempt=_retries, held=P.HeldItem.type, P.selectedItem, P.altFunctionUse, P.controlUseItem,
            P.releaseUseItem, P.mouseInterface, P.noItems, P.CCed, P.talkNPC, P.chest, P.channel,
            P.frozen, P.cursed, P.webbed, P.delayUseItem, Main.hasFocus,
            Main.drawingPlayerChat, Main.blockInput, Main.playerInventory, Main.ingameOptionsWindow,
            cursorItem=Main.mouseItem.type, request=LoadoutLabRuntime.FireMode.ToString()
        });
        if (_retries<=3) Still("input-release-"+_retries);
        _releaseTicks=3;
        LoadoutLabRuntime.SetNeutral();
    }
    private void Move(Vector2 feet)
    {
        if(P.Bottom.DistanceSQ(feet)>1200*1200)P.Teleport(feet-new Vector2(P.width/2,P.height),1);
        P.Bottom=feet; P.velocity=default; P.fallStart=(int)P.position.Y/16;
    }
    private void Gear(int slot,int type,int stack=1)=>P.inventory[slot]=type>0?new Item(type,stack):new Item();
    private void Equip(int f)
    {
        for(int k=0;k<3;k++)P.armor[k]=new Item(Conquest.Armor(f,k));
    }
    private bool Strike(NPC n,int damage=4000)
    {
        if(n==null||!n.active||n.immortal||n.dontTakeDamage||n.life<1||n.friendly)return false;
        P.ApplyDamageToNPC(n,damage,0f,1,crit:false,damageType:DamageClass.Generic,damageVariation:false);
        return true;
    }
    private void ClearFoes()
    {
        foreach(var n in Main.ActiveNPCs)if(n.ModNPC==null&&!n.boss&&!n.friendly&&n.damage>0)n.active=false;
    }
    private Vector2 OpenField()
    {
        int x=Main.spawnTileX,y=Math.Min(Main.spawnTileY,(int)Main.worldSurface-12);
        int w=123;
        while (Enumerable.Range(0,5).Any(s=>BastionMap.Bounds(s).Intersects(new Rectangle(x-w,y-84,w*2,96))))
        { x+=254; if(x>Main.maxTilesX-220)throw new InvalidOperationException("Open field unavailable"); }
        for(int i=x-w;i<=x+w;i++)
            for(int j=y-82;j<=y+8;j++)
            {
                var t=Main.tile[i,j];t.ClearEverything();
                if(j>=y){t.HasTile=true;t.TileType=TileID.GrayBrick;}
            }
        for(int i=x-w+2;i<x+w-1;i++)WorldGen.SquareTileFrame(i,y);
        for(int dx=-60;dx<=60;dx+=10)WorldGen.PlaceTile(x+dx,y-1,TileID.Torches,true,true);
        var pos=new Vector2(x*16+8,y*16);
        Move(pos);
        return pos;
    }
}

public sealed class ProbeGuard : ModPlayer
{
    public override bool PreKill(double damage,int hitDirection,bool pvp,ref bool playSound,
        ref bool genDust,ref PlayerDeathReason damageSource)
    {
        if(!Check.Running || Check.NaturalDamage) return true;
        Player.statLife=500;return false;
    }
}
public sealed class ProbeSpawn : GlobalNPC
{
    public override void EditSpawnRate(Player player,ref int spawnRate,ref int maxSpawns)
    {
        if(Check.Running)maxSpawns=0;
    }
}
