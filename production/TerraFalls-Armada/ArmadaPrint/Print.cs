using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;
namespace ArmadaPrint;

public sealed class ArmadaPrint : Mod {}
public sealed partial class Press : ModSystem {
    string job,worldPath;
    bool done,selected,loaded;
    int countdown,count;
    FileStream output;
    readonly Queue<Action> steps=new();
    readonly Dictionary<int,RenderTarget2D> targets=new();
    static Player P=>Main.LocalPlayer;
    static Mod Content=>ModLoader.GetMod("Warhammer40kMod");
    public override void Load(){
        if(Main.dedServ)return;
        var path=Environment.GetEnvironmentVariable("ARMADA_STUDIO");
        var ticket=Environment.GetEnvironmentVariable("ARMADA_KEY");
        if(string.IsNullOrEmpty(path)||ticket?.Length!=40)return;
        var dir=new DirectoryInfo(path);
        if(!dir.Name.StartsWith("rehearsal-armada-")||dir.Parent?.Name!="obj"||dir.LinkTarget!=null||
            Path.GetFullPath(Main.SavePath)!=Path.Combine(dir.FullName,"save")||
            new DirectoryInfo(Main.SavePath).LinkTarget!=null||File.ReadAllText(Path.Combine(path,"ticket"))!=ticket)return;
        worldPath=Path.Combine(Main.SavePath,"Worlds","Emberline.wld");
        if(!File.Exists(worldPath)||new FileInfo(worldPath).LinkTarget!=null)return;
        job=path;
        Main.OnPostDraw+=Drawn;
    }
    public override void Unload(){
        if(job==null)return;
        Main.OnPostDraw-=Drawn;
        output?.Dispose();
        foreach(var rt in targets.Values)rt.Dispose();
    }
    void Launch(){
        selected=true;
        if(Terraria.Social.SocialAPI.Cloud?.EnabledByDefault==true)throw new Exception("Local save required.");
        var p=new Player {name="Studio",difficulty=0};
        var starter=PlayerLoader.GetStartingItems(p,new[]{new Item(ItemID.CopperShortsword),new Item(ItemID.CopperPickaxe),new Item(ItemID.CopperAxe)},false);
        PlayerLoader.SetStartInventory(p,starter);
        var file=PlayerFileData.CreateAndSave(p);
        if(file.IsCloudSave||!file.Path.StartsWith(Main.SavePath+Path.DirectorySeparatorChar))throw new Exception("Wrong path");
        Player.GetFileData(file.Path,false).SetAsActive();
        var world=WorldFile.GetAllMetadata(worldPath,false);
        if(world==null||world.IsCloudSave||world.Name!="Emberline")throw new Exception("Wrong world");
        world.SetAsActive(); Main.menuMode=10;WorldGen.playWorld();
    }
    public override void OnWorldLoad(){
        if(!selected||Main.netMode!=NetmodeID.SinglePlayer||Main.ActiveWorldFileData.Path!=worldPath)return;
        Main.autoSave=false;loaded=true;
    }
    void Finish(bool passed,string reason){
        done=true;output?.Dispose();output=null;
        File.WriteAllText(Path.Combine(job,"result.json"),JsonSerializer.Serialize(new {passed,reason,count}));
        Main.instance.Exit();
    }
    void Drawn(GameTime time){
        if(done)return;
        try{
            if(!selected&&Main.gameMenu){
                if(Main.menuMode==0&&++countdown>4)Launch();return;
            }
            if(!loaded||Main.gameMenu||!P.active||Main.netMode!=NetmodeID.SinglePlayer)return;
            if(!Main.instance.IsActive)typeof(Game).GetProperty("IsActive")?.SetValue(Main.instance,true);
            if(++countdown<20)return;
            if(output==null){
                output=new FileStream(Path.Combine(job,"frames.rgba"),FileMode.CreateNew,FileAccess.Write);
                Prepare();
            }
            for(int j=0;j<12&&steps.Count>0;j++)steps.Dequeue()();
            if(steps.Count==0)Finish(true,"Rendered in-game content");
        }catch(Exception e){Finish(false,e.ToString());}
    }
    void Paint(string group,string key,string label,int index,int size,Action<SpriteBatch,Vector2> paint){
        var g=Main.instance.GraphicsDevice;
        var sb=Main.spriteBatch;
        if(!targets.TryGetValue(size,out var target))targets[size]=target=new RenderTarget2D(g,size,size,false,SurfaceFormat.Color,DepthFormat.None,0,RenderTargetUsage.PreserveContents);
        var saved=g.GetRenderTargets();
        g.SetRenderTarget(target);g.Clear(Color.Transparent);
        sb.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp,DepthStencilState.None,RasterizerState.CullNone);
        try{paint(sb,new Vector2(size/2));}
        finally{sb.End();g.SetRenderTargets(saved);}
        var buf=new Color[size*size];target.GetData(buf);
        int left=size,top=size,right=-1,bottom=-1;
        for(int i=0;i<buf.Length;i++){
            if(buf[i].A<5)continue;
            int x=i%size,y=i/size;
            left=Math.Min(left,x);right=Math.Max(right,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);
        }
        if(right<0){left=top=right=bottom=0;}
        int w=right-left+1,h=bottom-top+1;
        long pos=output.Position;
        for(int j=top;j<=bottom;j++)output.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(buf.AsSpan(j*size+left,w)));
        File.AppendAllText(Path.Combine(job,"atlas.jsonl"),JsonSerializer.Serialize(new {group,key,label,index,pos,w,h,left,top,size})+"\n");count++;
    }
    void ItemPic(string kind,int i,int type,string label){
        Main.instance.LoadItem(type);
        var item=new Item(type);
        var tex=TextureAssets.Item[type].Value;
        var frame=tex.Frame();
        var origin=frame.Size()*.5f;
        Paint(kind,item.ModItem.Name,label,i,320,(sb,center)=>{
            float scale=2f;
            if(item.ModItem.PreDrawInInventory(sb,center,frame,Color.White,Color.White,origin,scale))
                sb.Draw(tex,center,frame,Color.White,0f,origin,scale,SpriteEffects.None,0);
            item.ModItem.PostDrawInInventory(sb,center,frame,Color.White,Color.White,origin,scale);
        });
    }
    void Suit(int i){
        string name=AtlasIndex.Card(P,2,i).Title;
        var id=new[]{"Helm","Body","Legs"}.Select(n=>Content.Find<ModItem>($"Seal{n}{i:00}").Type).ToArray();
        for(int slot=0;slot<3;slot++)ItemPic("part",i*3+slot,id[slot],Lang.GetItemNameValue(id[slot]));
        var p=new Player {direction=1,bodyFrame=new Rectangle(0,0,40,56),legFrame=new Rectangle(0,0,40,56)};
        for(int slot=0;slot<3;slot++)p.armor[slot]=new Item(id[slot]);
        Paint("suit","Regalia"+i.ToString("00"),name,i,160,(sb,center)=>{
            var d=new PlayerDrawSet{
                Position=Main.screenPosition+center-new Vector2(10,20),drawPlayer=p,
                colorArmorHead=Color.White,colorArmorBody=Color.White,colorArmorLegs=Color.White,
                bodyVect=new Vector2(20,28),headVect=new Vector2(20,28),legVect=new Vector2(20,28),
                DrawDataCache=new List<DrawData>()};
            foreach(var layer in new PlayerDrawLayer[]{new RegaliaBackLayer(),new RegaliaLegsLayer(),new RegaliaBodyLayer(),new RegaliaHeadLayer(),new RegaliaShoulderLayer()}){
                layer.GetType().GetMethod("Draw",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(layer,new object[]{d});
            }
            foreach(var dd in d.DrawDataCache)dd.Draw(sb);
        });
    }
    void Enemy(ModNPC def,int pose,string group="npc",int state=0,int number=0){
        int type=def.Type;
        Main.instance.LoadNPC(type);
        var npc=new NPC();npc.SetDefaults(type);
        npc.IsABestiaryIconDummy=def.Name is not ("TrialsFoeNpc" or "TrialsObjectiveNpc" or "EpitaphChoirNode" or "EpitaphTombGate" or "BroodheartIncubator" or "ScourgeCounterNode" or "EnvoysEmissary");
        npc.ai[0]=state;npc.direction=-1;npc.spriteDirection=-1;npc.target=P.whoAmI;
        var tex=TextureAssets.Npc[type].Value;
        int rows=Math.Max(1,Main.npcFrameCount[type]);
        npc.frame=tex.Frame(1,rows,0,pose%rows);
        Paint(group,def.Name,Lang.GetNPCNameValue(type),group=="npc"?pose:number,group!="npc"?320:pose==0||npc.boss?768:384,(sb,center)=>{
            npc.Center=Main.screenPosition+center;
            if(npc.ModNPC.PreDraw(sb,Main.screenPosition,Color.White)){
                sb.Draw(tex,center,npc.frame,Color.White,0f,npc.frame.Size()*.5f,npc.scale,SpriteEffects.None,0);
            }
            npc.ModNPC.PostDraw(sb,Main.screenPosition,Color.White);
        });
    }
    void Titan(int stage){
        var type=typeof(AtlasIndex).Assembly.GetType("Warhammer40kMod.Common.Ascension.ColossusMechArt");
        var draw=type.GetMethod("DrawTitan",BindingFlags.Static|BindingFlags.NonPublic);
        Paint("walker","Titan"+stage,"巨像泰坦",stage,768,(sb,center)=>{
            var foot=Main.screenPosition+center+new Vector2(0,113);
            var cache=new List<DrawData>();
            draw.Invoke(null,new object[]{cache,foot,1,foot+new Vector2(550,-195),0f,0f,false,0f,0f,0f,34,ColossusSiegePhase.None,0,false,stage,false,1f,false,1f,0,0});
            foreach(var dd in cache)dd.Draw(sb);
        });
    }
    void Prepare(){
        if(Environment.GetEnvironmentVariable("ARMADA_PROOF")=="1")Proof();
        var known=Enumerable.Range(0,AtlasIndex.Count(6)).Select(i=>AtlasIndex.Card(P,6,i).Items.Single()).ToHashSet();
        foreach(int i in Enumerable.Range(0,AtlasIndex.Count(6)))steps.Enqueue(()=>{
            var a=AtlasIndex.Card(P,6,i);ItemPic("arm",i,a.Items.Single(),a.Title);
        });
        foreach(int i in Enumerable.Range(0,34))steps.Enqueue(()=>Suit(i));
        for(int s=0;s<=4;s++){int k=s;steps.Enqueue(()=>Titan(k));}
        foreach(var def in Content.GetContent<ModNPC>().OrderBy(t=>t.Name)){
            int n=Math.Min(16,Math.Max(1,Main.npcFrameCount[def.Type]));
            foreach(int pose in Enumerable.Range(0,n))steps.Enqueue(()=>Enemy(def,pose));
        }
        int idx=0;
        foreach(var item in Content.GetContent<ModItem>().OrderBy(t=>t.Name)){
            if(known.Contains(item.Type)||item.Name.StartsWith("SealBody")||item.Name.StartsWith("SealLegs")||item.Name.StartsWith("SealHelm"))continue;
            int j=idx++;
            steps.Enqueue(()=>ItemPic("supply",j,item.Type,Lang.GetItemNameValue(item.Type)));
        }
        var resolve=typeof(AtlasIndex).Assembly.GetType("Warhammer40kMod.Common.Ascension.TrialsCatalog")
            .GetMethod("Get",BindingFlags.Static|BindingFlags.NonPublic);
        foreach(int i in Enumerable.Range(0,34))steps.Enqueue(()=>{
            var a=(TrialsProfile)resolve.Invoke(null,new object[]{i});
            Enemy(Content.Find<ModNPC>("EnvoysEmissary"),0,"envoy",i,i);
            Enemy(Content.Find<ModNPC>("TrialsFoeNpc"),0,"duelist",i+((int)a.BossFoe<<6),i);
            Enemy(Content.Find<ModNPC>("TrialsFoeNpc"),0,"foe",i+((int)a.MainFoe<<6),i);
            Enemy(Content.Find<ModNPC>("TrialsObjectiveNpc"),0,"goal",i+((int)a.ObjKind<<6),i);
        });
    }
}

