// This source is compiled solely into the offline print companion, never into the shipped mod.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Terraria.DataStructures;
using Terraria.GameContent;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Content.Trophies;
namespace ArmadaPrint;

public sealed partial class Press {
    static readonly string[] Parts={"Helm","Body","Legs"};
    int Gear(int slot,int id)=>Content.Find<ModItem>($"Seal{Parts[slot]}{id:00}").Type;
    int Weapon(int id)=>AtlasIndex.Card(P,6,id).Items.Single();
    static void DrawLayer(PlayerDrawLayer layer,PlayerDrawSet d){
        if(!layer.GetDefaultVisibility(d))return;
        layer.GetType().GetMethod("Draw",BindingFlags.Instance|BindingFlags.NonPublic)
            .Invoke(layer,new object[]{d});
    }
    void Proof(){
        foreach(int i in Enumerable.Range(0,212)){
            steps.Enqueue(()=>Ground(i));
        }
        foreach(int i in Enumerable.Range(0,20)){
            foreach(int side in new[]{1,-1}){
                steps.Enqueue(()=>Pose(i*2+(side<0?1:0),i,side,-1,6));
                steps.Enqueue(()=>Pose(40+i*2+(side<0?1:0),i,side,-1,4,true));
            }
        }
        foreach(int i in Enumerable.Range(0,110)){
            if(i>=94&&i<=106)continue; // Captured in Veterans through the item and projectile renderers.
            foreach(int side in new[]{1,-1})
                steps.Enqueue(()=>Pose(i*2+(side<0?1:0),0,side,i,i<34?i:6));
        }
        foreach(int i in Enumerable.Range(0,34))steps.Enqueue(()=>Real(i,i,0,1,i));
        foreach(int i in Enumerable.Range(0,20))
            steps.Enqueue(()=>Real(34+i,6,i,i%2==0?1:-1,46,true));
    }
    void Ground(int i){
        int type=i<110?Weapon(i):Gear((i-110)%3,(i-110)/3);
        Main.instance.LoadItem(type);
        var item=new Item(type);
        var tex=TextureAssets.Item[type].Value;
        string file=i<110?$"Warhammer40kMod/Assets/Arsenal/Items/W{i:000}":
            $"Warhammer40kMod/Assets/Arsenal/Pieces/A{(i-110)/3:00}_{(i-110)%3}";
        if((i<94||i>106)&&item.ModItem.Texture!=file)throw new Exception($"wrong art {i} : {item.ModItem.Texture}");
        Paint("drop",item.ModItem.Name,item.Name,i,192,(sb,center)=>{
            float angle=.19f,scale=1f;
            item.Center=Main.screenPosition+center;
            if(item.ModItem.PreDrawInWorld(sb,Color.White,Color.White,ref angle,ref scale,0))
                sb.Draw(tex,center,null,Color.White,angle,tex.Size()*.5f,scale,SpriteEffects.None,0);
            item.ModItem.PostDrawInWorld(sb,Color.White,Color.White,angle,scale,0);
        });
    }
    Player Actor(int frame,int side,int weapon,int suit,bool mixed){
        var p=new Player {active=true,whoAmI=Main.myPlayer,direction=side,
            bodyFrame=new Rectangle(0,frame*56,40,56),legFrame=new Rectangle(0,frame*56,40,56)};
        int[] ids=mixed?new int[]{1,suit,7}:new int[]{suit,suit,suit};
        for(int slot=0;slot<3;slot++)p.armor[slot]=new Item(Gear(slot,ids[slot]));
        if(mixed){
            // A visible social helm over another faction's equipped helm.
            p.armor[10]=new Item(Gear(0,19));
            p.head=p.armor[10].headSlot;
        }
        else p.head=p.armor[0].headSlot;
        p.body=p.armor[1].bodySlot;p.legs=p.armor[2].legSlot;
        if(weapon>=0){
            p.inventory[0]=new Item(Weapon(weapon));p.selectedItem=0;
            p.itemAnimation=p.itemAnimationMax=15;
            p.itemRotation=-.20f*side;
        }
        if(frame>=6)p.velocity.X=side*3f;
        return p;
    }
    void Pose(int index,int frame,int side,int weapon,int suit,bool mixed=false){
        var p=Actor(frame,side,weapon,suit,mixed);
        var layer=new PlayerDrawLayer[]{new RegaliaBackLayer(),new RegaliaLegsLayer(),
            new RegaliaBodyLayer(),new RegaliaHeadLayer(),new InsigniaDrawLayer(),new EdgeDrawLayer(),
            new FusilladeDrawLayer(),new CanticlesDrawLayer(),new CohortHeldLayer(),
            new OrdnanceWeaponLayer(),new TrophyWeaponLayer(),new RegaliaShoulderLayer()};
        Paint(weapon<0?"pose":"hold",$"Test{index}","",index,weapon is 49 or 55 ? 896 : 224,(sb,center)=>{
            p.Center=Main.screenPosition+center;
            var d=new PlayerDrawSet{
                Position=p.position,drawPlayer=p,
                playerEffect=side<0?SpriteEffects.FlipHorizontally:SpriteEffects.None,
                colorArmorHead=Color.White,colorArmorBody=Color.White,colorArmorLegs=Color.White,
                bodyVect=new Vector2(20,28),headVect=new Vector2(20,28),legVect=new Vector2(20,28),
                DrawDataCache=new List<DrawData>()};
            foreach(var l in layer)DrawLayer(l,d);
            var atlas=ModContent.Request<Texture2D>("Warhammer40kMod/Assets/Arsenal/Regalia",
                ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
            var atlasEntries=d.DrawDataCache.Where(dd=>dd.texture==atlas).ToList();
            if(atlasEntries.Count!=10)throw new Exception($"Missing suit layer {index} {atlasEntries.Count}");
            foreach(var e in atlasEntries){
                var r=e.sourceRect.Value;
                int expected=mixed?((r.X/48) switch{4 or 7=>19,1 or 2 or 9=>7,_=>suit}):suit;
                if(r.Y!=56*expected)throw new Exception($"Bad slot {index} {r.X/48} {r.Y/56} expected {expected}");
            }
            var baseArt=new[]{"Helmet_Head","Breastplate_Body","Greaves_Legs"}.Select(n=>
                ModContent.Request<Texture2D>("Warhammer40kMod/Content/Items/Armor/Astartes"+n,ReLogic.Content.AssetRequestMode.ImmediateLoad).Value).ToArray();
            foreach(var t in baseArt)d.DrawDataCache.Add(new DrawData(t,center,Color.White));
            p.GetModPlayer<RegaliaPlayer>().TransformDrawData(ref d);
            if(d.DrawDataCache.Any(dd=>baseArt.Contains(dd.texture)))throw new Exception($"Backing visible {index}");
            bool used=false;
            foreach(var entry in d.DrawDataCache){
                var dd=entry;
                if(weapon>=0&&dd.texture==TextureAssets.Item[p.inventory[0].type].Value){
                    used=true;dd.color=Color.White;
                }
                dd.Draw(sb);
            }
            if(weapon>=0&&!used)File.AppendAllText(Path.Combine(job,"unseen.log"),$"{weapon} {side}\n");
        });
    }
    void Real(int index,int suit,int frame,int side,int weapon,bool mixed=false){
        var p=Actor(frame,side,weapon,suit,mixed);
        Paint("render",$"Player{index}","",index,288,(sb,center)=>{
            p.Center=Main.screenPosition+center;
            p.itemLocation=p.Center+new Vector2(10*side,0);
            sb.End();
            try{Main.PlayerRenderer.DrawPlayer(Main.Camera,p,p.position,0f,Vector2.Zero,0f,1f);}
            finally{sb.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp,DepthStencilState.None,RasterizerState.CullNone);}
        });
    }
}
