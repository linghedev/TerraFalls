using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Terraria.DataStructures;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Common.Chapters;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Counterplay;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Projectiles;
namespace FieldTest;
public sealed partial class Lab{
    void OrderAt(Order order,int x){
        Projectile.NewProjectile(Pilot.GetSource_Misc("wh40k_test_support"),At(x,-3),Vector2.Zero,ModContent.ProjectileType<Inbound>(),0,0,Main.myPlayer,(int)order,0,Pilot.whoAmI+1);
    }
    void Walker(Order mode)=>InvokeCue(Pilot.GetModPlayer<WalkerPilot>(),"Deploy",mode,true);
    void Phalanx(int x,int count,int step){
        for(int i=0;i<count;i++)Cast(i%6==5?"FlayedOne":"NecronWarrior",x+i*step);
    }
    void Team(float x,int count,float spacing,int altitude=0){
        for(int j=0;j<count;j++){
            int id=NPC.NewNPC(new EntitySource_Misc("drill"),(int)origin.X+(int)(x+j*spacing),(int)origin.Y-altitude-(altitude>0?j*41:0),ModContent.NPCType<Brother>(),0,j+1,origin.X+x+j*spacing+91,altitude>0?1:0);
            if(id<Main.maxNPCs)Main.npc[id].velocity=new Vector2(1,altitude>0?6:0);
        }
    }
    void RelaySet(int t){
        var r=Module<RefractionSystem>();
        if(t==0){
            ClearSet();Pilot.selectedItem=1;
            r.Handle(Pilot,0,0,origin);
            Require(r.IsBattle,"prism battle did not load");
            for(int i=0;i<541;i++)r.PostUpdateEverything();
            Place(Pilot,-323);
            InvokeCue(r,"RequestPhaseAdvance",RefractionStage.Phase3);
        }
        if(t==232){
            InvokeCue(r,"RequestPhaseAdvance",RefractionStage.Phase4);
            SetCue(r,"_disruptorCooldown",1750);
            var s=r.State;
            s.RelayCharge0=100;s.RelayCharge1=100;
            typeof(RefractionSystem).GetProperty("State").SetValue(r,s);
        }
        if(t>=105&&t<844&&Chief is NPC heart){
            if(t%83==31)InvokeCue(r,"FireAstrolabeLanceSalvo",heart,r.State,Pilot,7);
            if(t%57==19)for(int j=0;j<28;j++){
                var dir=(MathHelper.TwoPi*j/28f+t*.012f).ToRotationVector2();
                InvokeCue(heart.ModNPC,"FireSlash",heart.Center+dir*48,dir*6.7f,21,j%2==0);
            }
        }
        if(t==443){Pilot.selectedItem=2;Command("cool");}
        if(t==755)Pilot.selectedItem=1;
        if(t%20==0)Record("relay",new{t,r.State.RelayCharge2,r.State.CounterFireTick,r.State.RelayCyclesCleared});
        if(take is "siegeFinal" or "siegeFloor1"){
            // Pick up the final, exposed sliver of health. The column must actually hit.
            // No forced defeat. Respect the three relay condition and full in-game shatter.
            if(t==1054 && Chief is NPC target && r.State.RelayCyclesCleared>0){
                int aim=(int)(target.Center.X-origin.X);
                OrderAt(Order.Orbital,aim);
                Record("target",new{t,aim,health=target.life});
            }
            if(t==1154 && Chief is NPC weakened && r.State.RelayCyclesCleared>0){
                weakened.life=Math.Min(180,weakened.life);
                Record("lastStand",new{t,hp=weakened.life,x=weakened.Center.X-origin.X});
            }
        } else if(t==1014)OrderAt(Order.Orbital,-115);
    }
    partial void Front(){
        var a=Pilot;
        int f=Frame;
        var cp=a.GetModPlayer<CounterplayPlayer>();
        if(Ash){Armageddon(f);return;}
        Main.hideUI=f>=310&&f<626;
        if(f==0){
            ClearSet();Place(a,-255);a.selectedItem=2;
            Cast("NecronOverlord",174,111);Phalanx(226,10,49);
        }
        if(f==152)cp.TryTriggerEvade(-Vector2.UnitX);
        if(f==310){
            ClearSet();Place(a,-210);Walker(Order.Dreadnought);LineUp(52,13,56);
        }
        if(f==427||f==522)LineUp(129,11,47,2);
        if(f==626){
            Command("eject");ClearSet();Place(a,-211);a.selectedItem=1;
            Team(-570,7,61,422);BroodWave(160,16,48);OrderAt(Order.Airstrike,110);
        }
        if(f is 718 or 802 or 877)BroodWave(217,14,43);
        if(f==760)OrderAt(Order.Airstrike,40);
        if(f>=950)RelaySet(f-950);
        if(f==1146||f==1486||f==1677)Record("evade",new{ok=cp.TryTriggerEvade(f==1486?-Vector2.UnitX:Vector2.UnitX)});
        if(f==1355||f==1588)Record("block",new{ok=cp.TryTriggerParry()});
        float x=a.Center.X-origin.X,y=a.Bottom.Y-origin.Y;
        float S(int l,int h)=>Ease(f,l,h);
        Vector2 v=(Chief?.Center??At(64,-152))-origin;
        if(f<310){
            zoom=1.41f+.92f*S(0,108)-.57f*S(135,171)+.52f*S(225,308);
            camOffset=new Vector2(x*.39f+v.X*.47f,-203+94*S(0,106)+y*.39f);
        }else if(f<626){
            zoom=1.65f+1.4f*S(318,382)-.99f*S(459,513)+.71f*S(541,614);
            camOffset=new Vector2(x+112,-179+106*S(312,376)+y*.56f);
        }else if(f<950){
            zoom=1.12f+1.05f*S(640,733)-.51f*S(751,820)+.94f*S(832,930);
            camOffset=new Vector2(-151+241*S(635,912),-320+247*S(637,726)-58*(S(746,804)-S(815,882)));
        }else if(f<1740){
            zoom=1.18f+.51f*S(951,1119)-.52f*S(1176,1250)+.87f*S(1300,1444)-.39f*S(1528,1660);
            camOffset=Vector2.Lerp(new Vector2(0,-237),new Vector2((x+v.X)*.44f,(y+v.Y)*.44f-64),S(954,1102));
        }else{
            float push=S(1712,1851)-S(1939,2034);
            zoom=1.29f+1.16f*push;
            camOffset=new Vector2(277*push,-205+127*push);
            if(take is "siegeFinal" or "siegeFloor1"){
                float aim=S(1918,2050),pre=S(2050,2123),blast=S(2123,2141),last=S(2153,2250);
                camOffset=Vector2.Lerp(camOffset,new Vector2(182f-21f*pre,-166f+22f*blast),aim);
                zoom=MathHelper.Lerp(zoom,1.55f+.53f*pre-.51f*blast+.48f*last,aim);
                if(f==2123 || f==2248)kick=11;
            }
        }
    }
    partial void FrontInput(Player p){
        int f=Frame; if(Ash){AshInput(p,f);return;}
        var aim=Chief?.Center??At(320,-34);
        bool fire=false,alt=false;
        if(f<310){
            WalkTo(p,f<133?-188:-285);
            p.controlJump=f is >=138 and <152 or >=158 and <179;
            alt=f is 92 or 209;
        }else if(f<626){
            WalkTo(p,f<471?-146:f<534?33:-91);
            p.controlJump=f is >=445 and <459;
            aim=p.Center+new Vector2(310,10);
            fire=f>=370;alt=f==470;
        }else if(f<950){
            WalkTo(p,f<791?-127:11);fire=f>692;
            aim=p.Center+new Vector2(420,3);
        }else{
            WalkTo(p,f<1090?-277:f<1250?91:f<1452?-153:f<1549?167:f<1630?-190:334);
            p.controlJump=f is >=1025 and <1039 or >=1046 and <1065 or >=1234 and <1249 or >=1257 and <1274 or >=1460 and <1474 or >=1612 and <1626 or >=1631 and <1652;
            fire=f is >=971 and <1343 or >=1711 and <1845;
            alt=f is 1406 or 1515 or 1650;
        }
        Aim(p,aim,fire,alt);
    }
    void Armageddon(int f){
        var a=Pilot;
        Main.hideUI=true;
        if(f==0){
            ClearSet();Place(a,-244);a.selectedItem=1;
            Team(-863,13,49);Team(-731,7,65,380);BroodWave(44,27,36);
        }
        if(f>=0&&f<1020&&f%54==17)BroodWave(145,11,43);
        if(f>=0)foreach(var n in Main.ActiveNPCs){
            if(n.friendly||n.ModNPC==null||n.lifeMax>=390)continue;
            n.life=n.lifeMax=390;
            n.knockBackResist=.06f;
            n.velocity.X=-3.7f;
        }
        if(f==85||f==892)OrderAt(Order.Airstrike,131);
        if(f==293){Walker(Order.Knight);Phalanx(328,13,43);}
        if(f is 420 or 520 or 750 or 917)Phalanx(281,11,54);
        if(f==533){Command("eject");Place(a,-321);Module<ColossusSystem>().Handle(a,4,0,At(210,-27));}
        if(f is 608 or 795)OrderAt(Order.Orbital,185);
        if(f is 670 or 861){Team(-903,7,74,408);LineUp(202,12,62);}
        if(f is 726 or 916)kick=14;
        if(f>=1014&&f<=1076&&f%3==0){
            int j=(f-1014)/3;
            blasts.Add((f,At(MathF.Sin(j*4.2f)*j*42,-64-HashAt(j+17)%320)));
            kick=8;
        }
        if(f%40==0){var sys=Module<ColossusSystem>();Record("titan",new{f,state=sys.State.ToString(),sys.Charge,sys.Heat});}
        float S(int l,int h)=>Ease(f,l,h);
        if(f<293){
            zoom=1.19f+1.06f*S(0,135)-.66f*S(182,281);camOffset=new Vector2(-240+290*S(0,275),-234+151*S(0,104)-67*S(195,285));
        }else if(f<533){
            zoom=1.49f+1.02f*S(294,371)-1.12f*S(389,489);
            camOffset=new Vector2(-97+159*S(311,510),-238+146*S(309,369)-82*S(405,497));
        }else{
            zoom=1.08f+.79f*S(560,647)-.44f*S(683,749)+.42f*S(767,858)-.85f*S(890,1027);
            camOffset=new Vector2(-26-99*S(571,647)+154*S(670,763),-345+224*S(551,637)-78*S(684,743)-153*S(884,1028));
        }
    }
    void AshInput(Player p,int f){
        bool fire=f is >=14 and <290 or >=354 and <521 or >=607 and <1031;
        bool alt=f is 421 or 678 or 902;
        if(f>=0&&f<290)WalkTo(p,f<161?-111:-174);
        Aim(p,At(f>532?266:354,-32),fire&&!alt,alt);
    }
    partial void FrontArt(SpriteBatch b){
        PrismStorm(b);
        if(!Ash)return;
        SwarmFX(b);
        float flash=Ease(Frame,1045,1075);
        if(flash>0)Bar(b,At(-1550,-342),At(1550,-342),new Color(255,214,145,0)*flash,1500);
    }
}
public sealed class Brother:ModNPC {
    public override string Texture=>"Warhammer40kMod/Content/Items/Armor/AstartesHelmet";
    public override void SetDefaults(){
        NPC.width=24;NPC.height=44;NPC.lifeMax=400;NPC.friendly=true;NPC.dontTakeDamage=true;
        NPC.knockBackResist=0;NPC.aiStyle=-1;
    }
    public override void AI(){
        NPC.timeLeft=300;
        int tick=(int)NPC.ai[3]++;
        int j=(int)NPC.ai[0];
        if(NPC.velocity.Y==0&&tick>1&&NPC.ai[2]==1){
            NPC.ai[2]=0;
            for(int i=0;i<8;i++)Dust.NewDustPerfect(NPC.Bottom,Terraria.ID.DustID.Torch,Main.rand.NextVector2Circular(4,4));
        }
        NPC.velocity.X=Math.Clamp((NPC.ai[1]-NPC.Center.X)*.052f,-2.4f,2.4f);
        if((tick+j*11)%37==0&&NPC.ai[2]==0){
            var target=Main.npc.Where(n=>n.active&&!n.friendly&&n.Center.X>NPC.Center.X+22).OrderBy(n=>n.Center.X).FirstOrDefault();
            if(target!=null){
                Vector2 start=NPC.Center+new Vector2(25,2);
                var v=(target.Center-start).SafeNormalize(Vector2.UnitX)*13;
                Projectile.NewProjectile(NPC.GetSource_FromAI(),start,v,ModContent.ProjectileType<BoltProjectile>(),19,1,Main.myPlayer);
            }
        }
        Lighting.AddLight(NPC.Center,.62f,.64f,.98f);
    }
    public override bool PreDraw(SpriteBatch b,Vector2 screenPos,Color light){
        var pos=NPC.Bottom-screenPos-new Vector2(20,52);
        int j=(int)NPC.ai[0],t=(int)NPC.ai[3];
        int leg=NPC.ai[2]==1?5:Math.Abs(NPC.velocity.X)>.07f?7+(t/5)%12:0;
        Color tone=j%3==0?new Color(177,190,246):Color.White;
        void Part(string key,int x,int y,int w=40,int h=56){
            var tex=ModContent.Request<Texture2D>("Warhammer40kMod/Content/Items/Armor/Astartes"+key).Value;
            b.Draw(tex,pos,new Rectangle(x,y,w,h),tone);
        }
        Part("Greaves_Legs",0,leg*56);
        Part("Breastplate_Body",0,0,40,56);
        Part("Helmet_Head",0,0);
        var gun=ModContent.Request<Texture2D>("Warhammer40kMod/Content/Items/Weapons/Bolter").Value;
        var m=pos+new Vector2(30,32);
        b.Draw(gun,m,null,tone,0,gun.Size()*.5f,.77f,SpriteEffects.None,0);
        Part("Breastplate_Body",0,112);
        if(NPC.ai[2]==1)for(int i=0;i<3;i++)Dust.NewDustPerfect(NPC.Bottom,Terraria.ID.DustID.IceTorch,Vector2.UnitY*(i+1)*2);
        if((t+j*11)%37 is >0 and <5){
            var px=Terraria.GameContent.TextureAssets.MagicPixel.Value;
            b.Draw(px,new Rectangle((int)m.X+15,(int)m.Y-3,21,6),new Color(255,157,34,0));
            b.Draw(px,new Rectangle((int)m.X+17,(int)m.Y-6,5,12),new Color(255,250,163,0));
        }
        return false;
    }
}
