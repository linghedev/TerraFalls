using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FieldTest;
public sealed partial class Lab
{
    // On this flat rehearsal set the walkable deck is y = origin.Y. Flying attacks
    // in the release can continue through blocks. Keep the visual extent of each
    // actor in the open part of the set, including hanging cloth and moving boots.
    float RadiusBelow(NPC n) => n.ModNPC?.Name switch {
        "BrassAvatar" => 117,
        "OrchardColossus" => 188,
        "VelvetCantorNpc" => 108,
        "RefractionAvatar" => 100,
        "HiveTyrant" => 132,
        "NecronOverlord" => 95,
        _ => 0
    };
    bool FloorSet => Running && (take.StartsWith("godsFloor") || take.StartsWith("swarmFloor") || take.StartsWith("siegeFloor")) && ticks>=8;
    internal void LimitTravel(NPC n) {
        if(!FloorSet || !n.boss) return;
        float band=RadiusBelow(n);
        if(band==0)return;
        float clearance=origin.Y-Math.Max(band,n.height*.5f)-n.Center.Y;
        if(clearance<0){
            n.position.Y+=clearance;
            clearance=0;
        }
        if(n.velocity.Y>0){
            // Ease into the ground on swoops. Keep lateral momentum and subsequent lifts.
            n.velocity.Y=Math.Min(n.velocity.Y,clearance<36f?clearance*.42f:clearance);
        }
    }
    public override void PostUpdateNPCs(){
        if(!FloorSet)return;
        foreach(var n in Main.ActiveNPCs)if(n.boss)LimitTravel(n);
    }
    void CheckStage(){
        if(!FloorSet)return;
        foreach(var n in Main.ActiveNPCs){
            if(!n.boss || RadiusBelow(n)<=0)continue;
            float floor=origin.Y-n.Bottom.Y, margin=origin.Y-n.Center.Y-RadiusBelow(n);
            bool embedded=Collision.SolidCollision(n.position,n.width,n.height);
            Record("clearance",new{Frame,boss=n.ModNPC.Name,x=n.Center.X-origin.X,y=n.Center.Y-origin.Y,floor,margin,embedded});
            Require(!embedded&&floor>=0&&margin>=-.02f,"boss intersects solid stage");
        }
    }
}
