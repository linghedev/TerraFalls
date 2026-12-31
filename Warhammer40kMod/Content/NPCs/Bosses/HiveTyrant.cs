using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.NPCs.Legions;
using Warhammer40kMod.Content.NPCs.Tyranids;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Content.NPCs.Bosses;

[AutoloadBossHead]
public sealed class HiveTyrant : Commander
{
    protected override Order Seal => Order.Tyrant;
    protected override int Spoil => ModContent.ItemType<TyrantFang>();
    protected override Color Accent => new(247,150,97);
    protected override int SequenceLength => 4;
    protected override bool DashAttack => Move==1;
    protected override int ActionLength => Move==1?42:63;
    protected override int Windup => Move==3?69:Enraged?34:47;
    protected override float RushSpeed => Enraged?18:14;
    private float Gap => Final?86:111;

    public override void SetDefaults() => Body(97,122,7600,49,16);

    protected override void Reposition()
    {
        int side = NPC.Center.X<Target.Center.X ? -1:1;
        Vector2 shift = Move switch
        {
            1 => new Vector2(side*314,-132),
            3 => new Vector2(0,-280),
            _ => new Vector2(side*275,-199)
        };
        MoveTo(Target.Center+shift,12);
    }

    protected override void Tell()
    {
        if (Move==0) BattleEffects.Play("Chitin",NPC.Center,.83f,-.38f);
        else base.Tell();
    }

    private float Lane(int i) => Point.X + i*58;
    private bool Safe(int i) => Math.Abs(i-(Cycle%3==0?-2:2))*58<Gap*.5f;
    protected override void TelegraphArt(float fraction)
    {
        if (Move!=3) { base.TelegraphArt(fraction); return; }
        for(int i=-6;i<=6;i++)
        {
            var p = new Vector2(Lane(i),Point.Y-352);
            if (Safe(i)) continue;
            BattleEffects.Line(p,p+Vector2.UnitY*434,Accent*(.24f+fraction*.38f),2);
            BattleEffects.Line(p+Vector2.UnitY*120,p+Vector2.UnitY*(121+fraction*103),Accent,4);
        }
    }

    protected override Vector2 AimPoint() => Move==3 ? Target.Center : base.AimPoint();

    protected override void Act()
    {
        switch(Move)
        {
            case 0:
                if (Tick==1)
                {
                    Call<TyranidWarrior>(Floor(-338),1);
                    Call<TyranidHormagaunt>(Floor(-272),Enraged?4:2);
                    Call<Termagant>(Floor(-377),Enraged?3:1);
                    if(Enraged)Call<TyranidHormagaunt>(Floor(304),4);
                    BattleEffects.Play("Roar",NPC.Center,.71f,.22f);
                }
                break;
            case 1:
                Rush(34);
                if (Tick==32) Corona(Payload.Scythe,Enraged?10:7,4.9f,LineOfFire.ToRotation());
                break;
            case 2:
                if (Tick is 1 or 24 or 47)
                {
                    Volley(Payload.Spine,LineOfFire.RotatedBy(.19f*Math.Sin(Tick*.13))*8,Enraged?7:5,.18f);
                    BattleEffects.Play("Spit",NPC.Center);
                }
                break;
            default:
                if (Tick!=1 && (!Enraged || Tick!=23)) break;
                for(int i=-6;i<=6;i++)
                {
                    if(Safe(i)) continue;
                    Volley(Payload.Spine,Vector2.UnitY*7,from:new Vector2(Lane(i),Point.Y-348));
                }
                BattleEffects.Play("Chitin",NPC.Center,.7f,-.16f);
                break;
        }
    }
}
