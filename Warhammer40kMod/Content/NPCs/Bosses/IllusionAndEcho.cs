using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Content.NPCs.Bosses;

[AutoloadBossHead]
public sealed class LordOfChange : Commander
{
    protected override Order Seal => Order.Change;
    protected override int Spoil => ModContent.ItemType<PrismEye>();
    protected override Color Accent => new(87,181,255);
    protected override string Voice => "Blink";
    protected override int SequenceLength => 4;
    protected override bool DashAttack => false;
    protected override int Windup => Move==1?60:42;
    protected override int ActionLength => Move==3?95:68;
    protected override int Rest => Enraged?29:37;
    protected override bool Contact => false;

    public override void SetDefaults() => Body(73,106,9850,39,16);

    protected override void Reposition()
    {
        float t = NPC.whoAmI + Main.GameUpdateCount*.014f;
        Vector2 orbit = new(MathF.Cos(t)*324, -219+MathF.Sin(t)*76);
        MoveTo(Target.Center+orbit,11.5f);
    }

    protected override Vector2 AimPoint()
    {
        if(Move!=1)return base.AimPoint();
        return BossTerrain.Reachable(NPC, Target.Center+new Vector2(NPC.Center.X<Target.Center.X?318:-318,-167));
    }

    protected override void TelegraphArt(float fraction)
    {
        if (Move==1)
        {
            BattleEffects.Ring(Point,57,Accent,3,6,fraction*3);
            BattleEffects.Ring(Point,45*(1-fraction)+10,Color.LightBlue,2,3,-fraction*3);
            BattleEffects.Line(NPC.Center,Point,Accent*.37f,2);
        }
        else base.TelegraphArt(fraction);
    }

    protected override void Act()
    {
        switch(Move)
        {
            case 0:
                if(Tick==1)
                {
                    for(int sign=-1;sign<=1;sign+=2)
                        Call<MirrorShard>(Target.Center+new Vector2(265*sign,-143),Final?3:2);
                    if(Final)Call<MirrorShard>(Target.Center-Vector2.UnitY*261,3);
                    BattleEffects.Play("Blink",NPC.Center);
                    if (Cycle == 0 && Authority && !Common.Chapters.ChapterWorld.World.Ours(NPC))
                        Words.Announce("Boss.Mirrors", Accent);
                }
                if (Tick==42) Volley(Payload.Prism,LineOfFire*6,3,.22f);
                break;
            case 1:
                if(Tick==1)
                {
                    BattleEffects.Burst(NPC.Center,Accent,18);
                    NPC.Center = Point = BossTerrain.Reachable(NPC, Point);
                    if(Authority)NPC.netUpdate=true;
                    BattleEffects.Play("Blink",NPC.Center,.71f,-.17f);
                    BattleEffects.Burst(NPC.Center,Color.Gold,20);
                }
                if(Tick is 24 or 54) Corona(Payload.Feather,Enraged?15:11,3.81f,Tick*.086f);
                break;
            case 2:
                if(Tick%18==1)
                {
                    Volley(Payload.Feather,LineOfFire.RotatedBy(MathF.Sin(Tick*.11f)*.36f)*4.24f,
                        Enraged?5:3,.22f);
                    BattleEffects.Play("Warp",NPC.Center,.44f);
                }
                break;
            default:
                if(Tick%9==1)
                {
                    for(int i=0;i<(Final?4:3);i++)
                    {
                        float a=Tick*.044f+i*MathHelper.TwoPi/(Final?4:3);
                        Volley(Payload.Prism,a.ToRotationVector2()*4.57f,curve:.008f);
                    }
                }
                break;
        }
    }
}

[AutoloadBossHead]
public sealed class KeeperOfSecrets : Commander
{
    protected override Order Seal => Order.Secrets;
    protected override int Spoil => ModContent.ItemType<DiscordPearl>();
    protected override Color Accent => new(255,113,201);
    protected override string Voice => "Sonic";
    protected override int SequenceLength => 5;
    protected override bool DashAttack => Move is 0 or 1 or 4;
    protected override float RushSpeed => Enraged?22:19;
    protected override int Windup => DashAttack ? Enraged?24:32 : Move==3?69:43;
    protected override int ActionLength => DashAttack?32:Move==3?94:63;
    protected override int Rest => DashAttack?23:39;

    public override void SetDefaults() => Body(68,105,10100,50,16);

    protected override void Reposition()
    {
        float side=NPC.Center.X<Target.Center.X?-1:1;
        Vector2 angle = Move switch
        {
            0 => new Vector2(side*368,-75),
            1 => new Vector2(side*291,-234),
            3 => new Vector2(side*147,-135),
            4 => new Vector2(side*381,-37),
            _ => new Vector2(side*308,-92)
        };
        MoveTo(Target.Center+angle,16,.185f);
    }

    protected override Vector2 AimPoint() => Move==3?Target.Center:base.AimPoint();

    protected override void Tell()
    {
        base.Tell();
        if (Move==3 && Cycle<SequenceLength && Authority) Words.Announce("Boss.Echo",Accent);
    }

    protected override void TelegraphArt(float fraction)
    {
        if(Move!=3){ base.TelegraphArt(fraction); return; }
        BattleEffects.Ring(Point,186,Accent*.72f,3,44);
        BattleEffects.Ring(Point,186*(1-fraction)+7,Color.Pink,3,42);
        BattleEffects.Sight(Point,27,Accent,fraction*4);
    }

    public override void PostDraw(Microsoft.Xna.Framework.Graphics.SpriteBatch batch,Vector2 screenPos,Color light)
    {
        if (!Casting || Move!=3 || NPC.IsABestiaryIconDummy) return;
        BattleEffects.Ring(Point,186,Accent*.64f,2,50);
        BattleEffects.Ring(Point,186-((Tick*3)%186),Accent*.7f,4,32);
        BattleEffects.Ring(Point,36,Color.White*.81f,2,6,Tick*.072f);
    }

    protected override void Act()
    {
        if (DashAttack)
        {
            Rush(28);
            if(Final && Tick==22) Volley(Payload.Echo,-LineOfFire*5.4f,3,.44f);
            return;
        }
        if (Move==2)
        {
            if(Tick%17==1)
            {
                Volley(Payload.Echo,LineOfFire.RotatedBy(MathF.Sin(Tick*.14f)*.19f)*6.21f,Enraged?4:3,.35f);
                BattleEffects.Play("Sonic",NPC.Center,.5f);
            }
            return;
        }
        // The pull is resisted by walking out of the visible circle. Clients
        // integrate only their own player, as with normal Terraria movement.
        if (Tick<64 && Main.netMode!=NetmodeID.Server)
        {
            var player=Main.LocalPlayer;
            float d=player.Distance(Point);
            if (!player.dead && d>10 && d<186)
                player.velocity += player.DirectionTo(Point) * (Enraged?.27f:.18f);
        }
        if (Tick==1)BattleEffects.Play("Sonic",Point,.75f,-.34f);
        if (Tick is 58 or 80)
        {
            int count=Enraged?12:9;
            for(int i=0;i<count;i++)
                Volley(Payload.Echo,(Tick*.058f+i*MathHelper.TwoPi/count).ToRotationVector2()*4.78f,from:Point);
            BattleEffects.Burst(Point,Accent,27,8);
        }
    }
}
