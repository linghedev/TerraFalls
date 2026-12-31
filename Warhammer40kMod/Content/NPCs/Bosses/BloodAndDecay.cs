using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.NPCs.Legions;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Content.NPCs.Bosses;

[AutoloadBossHead]
public sealed class Bloodthirster : Commander
{
    protected override Order Seal => Order.Blood;
    protected override int Spoil => ModContent.ItemType<BloodEmber>();
    protected override Color Accent => new(255,73,47);
    protected override int SequenceLength => 4;
    protected override bool DashAttack => Move is 0 or 2;
    protected override int Windup => DashAttack ? Enraged?28:43 : 54;
    protected override float RushSpeed => Final?20.8f:Enraged?18f:15.6f;
    protected override int ActionLength => DashAttack?45:68;
    protected override int Rest => Final?28:Enraged?36:49;

    public override void SetDefaults() => Body(81,111,11400,57,18);

    protected override void Reposition()
    {
        int side = NPC.Center.X<Target.Center.X ? -1 : 1;
        float height = Move switch { 0 => -127, 2 => -41, 3 => -254, _ => -174 };
        MoveTo(Target.Center + new Vector2(side*(Move==3?125:341),height),Enraged?13:9);
    }

    protected override void BeginPhase()
    {
        base.BeginPhase();
        Call<Berserker>(Floor(250*(Cycle%2==0 ? -1:1)),1);
        if(Enraged && !Final && Authority) Words.Announce("Boss.Rage",Accent);
    }

    protected override void Act()
    {
        if (DashAttack)
        {
            Rush(35);
            if (Enraged && Tick is 9 or 20 or 31)
            {
                Vector2 cross = new(-LineOfFire.Y,LineOfFire.X);
                Volley(Payload.Blood,cross*4.4f);
                Volley(Payload.Blood,-cross*4.4f);
            }
            return;
        }
        if (Move==1)
        {
            if (Tick is 1 or 33)
            {
                Volley(Payload.Scythe,LineOfFire*6.7f,Enraged?7:5,.19f,Tick==1?.009f:-.009f);
                BattleEffects.Play("Cleave",NPC.Center);
            }
        }
        else
        {
            if (Tick%14==1)
            {
                float angle = Tick*.036f + Cycle*.27f;
                for(int i=0;i<(Final?6:4);i++)
                    Volley(Payload.Blood,(angle+i*MathHelper.TwoPi/(Final?6:4)).ToRotationVector2()*5.2f);
            }
            if (Tick==6) BattleEffects.Play("Roar",NPC.Center,.7f,.18f);
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo)
        => target.AddBuff(BuffID.Bleeding,225);
}

[AutoloadBossHead]
public sealed class GreatUncleanOne : Commander
{
    protected override Order Seal => Order.Plague;
    protected override int Spoil => ModContent.ItemType<RotHeart>();
    protected override Color Accent => new(189,235,66);
    protected override bool FloorBound => true;
    protected override bool DashAttack => false;
    protected override int Windup => Move==1?58:47;
    protected override int ActionLength => Move==1?76:69;
    protected override int Rest => Enraged?38:51;
    public override void SetDefaults()
    {
        Body(104,108,13200,48,22);
        NPC.buffImmune[BuffID.Poisoned] = NPC.buffImmune[BuffID.Venom] = true;
    }

    protected override Vector2 AimPoint()
    {
        if(Move!=1) return Target.Center;
        var where=Target.Bottom+new Vector2(Math.Clamp(Target.velocity.X*14,-110,110),0);
        if(Crusade.Ground(where,out var floor,NPC.width,NPC.height,10,17)) where=floor;
        return where-Vector2.UnitY*(NPC.height*.5f+2);
    }

    protected override void Tell()
    {
        base.Tell();
        if (Move==2 && Authority) Words.Announce("Boss.Buds",Accent);
    }

    protected override void TelegraphArt(float fraction)
    {
        if (Move!=1) { base.TelegraphArt(fraction); return; }
        Vector2 feet = Point+Vector2.UnitY*(NPC.height*.5f);
        BattleEffects.Line(feet-new Vector2(91,0),feet+new Vector2(91,0),Accent,5);
        BattleEffects.Ring(Point,114-fraction*43,Accent*.67f,3);
        BattleEffects.Line(Point-Vector2.UnitY*218,Point,Accent*.46f,3);
    }

    protected override void Act()
    {
        if (Move==0)
        {
            if (Tick is 1 or 34)
            {
                float seconds = 46;
                Vector2 v=(Point-NPC.Center)/seconds - Vector2.UnitY*(seconds*.085f);
                Volley(Payload.Acid,v,Enraged?7:5,.21f,gravity:.17f);
                BattleEffects.Play("Spit",NPC.Center,.76f,-.24f);
            }
        }
        else if (Move==1)
        {
            const int span=43;
            if(Tick<=span)
            {
                float t=Tick/(float)span;
                Vector2 arc=Vector2.Lerp(LaunchPoint,Point,t)-Vector2.UnitY*(t*(1-t)*820);
                NPC.velocity = arc-NPC.Center;
            }
            else NPC.velocity=Vector2.Zero;
            if (Tick==span+1)
            {
                BattleEffects.Kick(NPC.Bottom,9.5f,1200);
                BattleEffects.Play("Landing",NPC.Bottom);
                for(int side=-1;side<=1;side+=2)
                {
                    Volley(Payload.Acid,new Vector2(side*5,-5),3,.28f,gravity:.21f);
                    Call<Nurgling>(Floor(side*121),Enraged?4:2);
                }
            }
        }
        else if(Tick==1)
        {
            Call<BlightBud>(Floor(-242),3);
            Call<BlightBud>(Floor(246),3);
            if(Final)Call<BlightBud>(Floor(78),3);
            BattleEffects.Burst(NPC.Center,Accent,32,7);
        }
        else if(Tick==48) Volley(Payload.Acid,new Vector2(0,-8),8,.39f,gravity:.235f);
    }
}
