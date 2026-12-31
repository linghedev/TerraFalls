using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Content.NPCs.Bosses;

public abstract class Commander : ModNPC
{
    protected abstract Order Seal { get; }
    protected abstract int Spoil { get; }
    protected abstract Color Accent { get; }
    protected virtual string Voice => "Roar";
    protected virtual int Rest => Enraged ? 32 : 54;
    protected virtual int Windup => Enraged ? 36 : 48;
    protected virtual int ActionLength => 54;
    protected virtual int SequenceLength => 3;
    protected virtual bool Contact => true;
    protected virtual bool DashAttack => Move == 0;
    protected virtual bool FloorBound => false;
    protected virtual float RushSpeed => Enraged ? 18f : 14f;
    protected bool Authority => Main.netMode != NetmodeID.MultiplayerClient;
    protected int Step => (int)NPC.ai[0];
    protected int Tick => (int)NPC.ai[1];
    protected int Cycle => (int)NPC.ai[2];
    protected int Move => Cycle % SequenceLength;
    protected bool Enraged => NPC.ai[3] >= 1;
    protected bool Final => NPC.ai[3] >= 2;
    protected float Health => NPC.life / (float)NPC.lifeMax;
    protected int Facing => NPC.direction;
    protected Player Target => Main.player[NPC.target];
    protected Vector2 Point, LaunchPoint;
    protected Vector2 LineOfFire => (Point-LaunchPoint).SafeNormalize(Vector2.UnitX*Facing);
    protected Vector2 TowardPlayer => (Target.Center-NPC.Center).SafeNormalize(Vector2.UnitX*Facing);
    protected int RoundDamage => (Final?30:Enraged?26:22);
    private int _abandon;
    private const int Arrival=0, Telegraph=1, Strike=2, Retreat=3, Transition=4;
    protected bool Warning => Step == Telegraph;
    protected bool Casting => Step == Strike;

    internal Color BannerColor => Accent;
    internal bool Preparing => Warning;
    internal int Phase => (int)NPC.ai[3];
    internal float Charge => Warning ? (float)Tick / Windup : Casting ? 1 - (float)Tick / ActionLength : 0;
    internal string Cue => Step switch
    {
        Arrival => "Arrival",
        Transition => "Transition",
        Telegraph or Strike => Name + Move,
        _ => "Regroup"
    };

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 10;
        NPCID.Sets.TrailCacheLength[Type] = 7;
        NPCID.Sets.TrailingMode[Type] = 0;
        NPCID.Sets.BossBestiaryPriority.Add(Type);
    }

    protected void Body(int width,int height,int life,int damage,int defense)
    {
        NPC.width = width;
        NPC.height = height;
        NPC.lifeMax = life;
        NPC.defense = defense;
        NPC.damage = damage;
        NPC.knockBackResist = 0;
        NPC.value = Item.buyPrice(gold:6);
        NPC.aiStyle = -1;
        NPC.boss = true;
        NPC.noGravity = NPC.lavaImmune = NPC.netAlways = true;
        NPC.noTileCollide = false;
        NPC.npcSlots = 8;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
        NPC.buffImmune[BuffID.Confused] = true;
        if (!Main.dedServ) Music = MusicLoader.GetMusicSlot(Mod,"Assets/Music/LastLight");
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry entry)
    {
        entry.Info.Add(BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Surface);
        entry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.Warhammer40kMod.Bestiary."+Name));
    }

    public override void OnSpawn(IEntitySource source)
    {
        // Terraria applies its own group factor on Expert and Master. On
        // Classic, count only defenders present at the start of this battle.
        if (Main.netMode!=NetmodeID.Server || Main.expertMode) return;
        int count=0;
        foreach (var p in Main.ActivePlayers)
            if (!p.dead && !p.ghost && p.DistanceSQ(NPC.Center)<=2400*2400) count++;
        if (count<2) return;
        float factor=1 + Math.Min(3,count-1)*.5f + Math.Clamp(count-4,0,4)*.15f;
        NPC.life = NPC.lifeMax = (int)Math.Round(NPC.lifeMax * factor);
        NPC.netUpdate = true;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers,float balance,float bossAdjustment)
    {
        NPC.lifeMax = (int)(NPC.lifeMax * .75f * balance * bossAdjustment);
        NPC.damage = (int)(NPC.damage * .84f);
    }

    public override bool CheckActive() => false;

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
    {
        cooldownSlot = ImmunityCooldownID.Bosses;
        return Contact && _abandon==0 && Step is not Arrival and not Transition &&
            (!Warning || !DashAttack) && !Collision.SolidCollision(NPC.position,NPC.width,NPC.height);
    }

    public override void SendExtraAI(BinaryWriter w)
    {
        // A late joiner cannot infer the original party size.
        w.Write(NPC.lifeMax);
        w.Write(NPC.life);
        w.Write(Point.X);w.Write(Point.Y);w.Write(LaunchPoint.X);w.Write(LaunchPoint.Y);
        w.Write((byte)Math.Min(_abandon,255));
        WriteSpecific(w);
    }

    public override void ReceiveExtraAI(BinaryReader r)
    {
        NPC.lifeMax = r.ReadInt32();
        NPC.life = r.ReadInt32();
        Point = new Vector2(r.ReadSingle(),r.ReadSingle());
        LaunchPoint = new Vector2(r.ReadSingle(),r.ReadSingle());
        _abandon = r.ReadByte();
        ReadSpecific(r);
    }

    protected virtual void WriteSpecific(BinaryWriter w) { }
    protected virtual void ReadSpecific(BinaryReader r) { }

    private void Enter(int step)
    {
        NPC.ai[0] = step;
        NPC.ai[1] = 0;
        if (Authority) NPC.netUpdate = true;
    }

    protected virtual Vector2 AimPoint() => Target.Center + Target.velocity * (DashAttack ? 12 : 7);
    protected virtual void Tell()
    {
        if (DashAttack) BattleEffects.Play("Lock",NPC.Center,.5f);
        else BattleEffects.Play("Overload",NPC.Center,.37f);
    }

    protected virtual void BeginPhase()
    {
        BattleEffects.Burst(NPC.Center,Accent,29,9);
        BattleEffects.Play(Voice,NPC.Center,.79f,Final?-.18f:.13f);
        BattleEffects.Kick(NPC.Center,6,1350);
    }

    private void Acquire()
    {
        LaunchPoint = NPC.Center;
        Point = AimPoint();
        NPC.velocity = Vector2.Zero;
        Enter(Telegraph);
        Tell();
    }

    protected void MoveTo(Vector2 destination, float topSpeed=8, float acceleration=.13f)
    {
        Vector2 delta = destination-NPC.Center;
        Vector2 v = delta.SafeNormalize(Vector2.Zero)*Math.Min(topSpeed,delta.Length()*.074f);
        NPC.velocity = Vector2.Lerp(NPC.velocity,v,acceleration);
    }

    protected virtual void Reposition()
    {
        int side = NPC.Center.X<Target.Center.X ? -1:1;
        Vector2 aim = Target.Center + new Vector2(side*(DashAttack?335:294),FloorBound?-54:-169);
        if (FloorBound && Crusade.Ground(aim,out var floor,NPC.width,NPC.height,15,14))
            aim = floor - Vector2.UnitY * (NPC.height*.5f+2);
        MoveTo(aim,Enraged?10.4f:7.8f);
    }

    public override void AI()
    {
        if (Step is Arrival or Retreat or Transition || !NPC.HasValidTarget) NPC.TargetClosest(false);
        if (!NPC.HasValidTarget || NPC.DistanceSQ(Target.Center)>2920*2920)
        {
            NPC.TargetClosest(false);
            if (!NPC.HasValidTarget || NPC.DistanceSQ(Target.Center)>2920*2920)
            {
                NPC.velocity = Vector2.Lerp(NPC.velocity,new Vector2(0,-7),.065f);
                if (++_abandon>135 && Authority)
                {
                    BattleOrigin.Clear(master:NPC.whoAmI+1);
                    BattleOrigin.Remove(NPC);
                    Words.Announce("Campaign.Retreat",Color.LightSalmon);
                }
                return;
            }
        }
        _abandon = 0;
        NPC.timeLeft = 750;
        NPC.direction = NPC.spriteDirection = (Warning || Casting && DashAttack ? LineOfFire.X : TowardPlayer.X) < 0 ? -1 : 1;
        if (Step!=Transition && Step!=Arrival && (!Enraged && Health<=.58f || !Final && Health<=.23f))
        {
            NPC.ai[3] = Health<=.23f?2:1;
            NPC.velocity *= .35f;
            Enter(Transition);
            BeginPhase();
        }

        NPC.dontTakeDamage = Step==Arrival && Tick<32 || Step==Transition && Tick<29;
        NPC.ai[1]++;
        if (!Main.dedServ) Lighting.AddLight(NPC.Center,Accent.ToVector3()*(Enraged?.8f:.5f));
        switch (Step)
        {
            case Arrival:
                if (Tick==1)
                {
                    BattleEffects.Play(Voice,NPC.Center,.86f);
                    BattleEffects.Burst(NPC.Center,Accent,30,8);
                    ArrivalAction();
                }
                Reposition();
                if (Tick>=88) Acquire();
                break;
            case Telegraph:
                NPC.velocity = Vector2.Zero;
                if (Tick==Windup-12) BattleEffects.Burst(NPC.Center,Accent,14,5);
                TelegraphTick();
                if (Tick>=Windup) Enter(Strike);
                break;
            case Strike:
                Act();
                if (Tick>=ActionLength)
                {
                    NPC.velocity *= .36f;
                    NPC.ai[2]++;
                    Enter(Retreat);
                }
                break;
            case Transition:
                Reposition();
                if (Tick>=57) Acquire();
                break;
            default:
                Reposition();
                if (Tick>=Math.Max(17,Rest-(Final?10:0))) Acquire();
                break;
        }
        Passive();
    }

    protected virtual void TelegraphTick() { }
    protected virtual void Passive() { }
    protected virtual void ArrivalAction() { }
    protected abstract void Act();

    protected void Rush(int frames)
    {
        if (Tick==1)
        {
            BattleEffects.Play("Rush",NPC.Center,.79f);
            BattleEffects.Kick(NPC.Center,4);
        }
        if (Tick<=frames) NPC.velocity = LineOfFire*RushSpeed;
        else NPC.velocity *= .86f;
        if (Tick%3==0) BattleEffects.Sparks(NPC.Center,DustID.Smoke,4,3,1.4f,-NPC.velocity*.21f);
    }

    protected void Volley(Payload mode, Vector2 velocity,int count=1,float separation=.16f,
        float curve=0,float gravity=0, Vector2? from=null,int damage=0)
        => HostileVolley.Fire(NPC,from??NPC.Center,velocity,mode,damage==0?RoundDamage:damage,count,separation,curve,gravity);

    protected void Corona(Payload mode,int rays,float speed,float offset=0,float curve=0)
    {
        for(int i=0;i<rays;i++)
            Volley(mode,(offset+MathHelper.TwoPi*i/rays).ToRotationVector2()*speed,curve:curve);
        BattleEffects.Burst(NPC.Center,Accent,15,6);
    }

    protected int Adds<T>() where T:ModNPC
    {
        int count=0;
        foreach(var n in Main.ActiveNPCs)
            if (n.ModNPC is T && n.GetGlobalNPC<BattleOrigin>().Master==NPC.whoAmI+1) count++;
        return count;
    }

    protected int Call<T>(Vector2 feet,int cap,float extra=0) where T:ModNPC
    {
        if (!Authority || Adds<T>()>=cap || !WorldGen.InWorld((int)feet.X/16,(int)feet.Y/16,15)) return -1;
        int slot = NPC.NewNPC(NPC.GetSource_FromAI(),(int)feet.X,(int)feet.Y,ModContent.NPCType<T>(),
            ai0:0,ai1:0,ai2:0,ai3:extra,Target:NPC.target);
        if (slot>=Main.maxNPCs) return -1;
        var n = Main.npc[slot];
        n.value = 0;
        n.netUpdate = true;
        return slot;
    }

    protected Vector2 Floor(int dx)
    {
        Vector2 pos = Target.Bottom+new Vector2(dx,0);
        return Crusade.Ground(pos,out Vector2 site,44,59,14,22)?site:pos;
    }

    public override void FindFrame(int height)
    {
        NPC.frameCounter += .12 + Math.Min(18,NPC.velocity.Length())*.015;
        NPC.frame.Y = height*(Warning?7:Casting?8:Step==Transition?9:1+(int)NPC.frameCounter%6);
    }

    protected virtual void TelegraphArt(float fraction)
    {
        if (DashAttack)
        {
            Vector2 end = LaunchPoint + LineOfFire*RushSpeed*35;
            BattleEffects.Line(LaunchPoint,end,Accent*(.14f+fraction*.15f),NPC.height*.58f);
            BattleEffects.Line(LaunchPoint,end,Accent*.82f,2.4f);
            BattleEffects.Sight(Point,18,Accent,fraction*2.4f);
        }
        else
        {
            BattleEffects.Ring(NPC.Center,NPC.width*.58f+(1-fraction)*39,Accent*.83f,3,28);
            BattleEffects.Sight(Point,19,Accent,fraction*2);
        }
    }

    public override bool PreDraw(SpriteBatch sb,Vector2 screenPos,Color drawColor)
    {
        if (NPC.IsABestiaryIconDummy) return true;
        if (Warning) TelegraphArt(Tick/(float)Windup);
        if (Step==Transition)
            BattleEffects.Ring(NPC.Center,NPC.width*.43f + Tick*2.8f,Accent*(1-Tick/57f),4,32);
        if (Casting && DashAttack)
        {
            var texture = TextureAssets.Npc[Type].Value;
            for (int k=NPC.oldPos.Length-1;k>=1;k-=2)
            {
                if (NPC.oldPos[k]==Vector2.Zero) continue;
                Vector2 where = NPC.oldPos[k]+new Vector2(NPC.width*.5f,NPC.height+4)-screenPos;
                sb.Draw(texture,where,NPC.frame,Accent*((1-k/7f)*.34f*BattleEffects.Flash),NPC.rotation,
                    new Vector2(NPC.frame.Width*.5f,NPC.frame.Height),NPC.scale,
                    Facing>0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None,0);
            }
        }
        return true;
    }

    public override void DrawEffects(ref Color drawColor)
    {
        drawColor = Color.Lerp(drawColor, Color.White,.34f);
        if (Final) drawColor = Color.Lerp(drawColor,Accent,.21f);
    }

    public override void BossHeadSpriteEffects(ref SpriteEffects effects) =>
        effects = Facing>0?SpriteEffects.FlipHorizontally:SpriteEffects.None;

    public override void HitEffect(NPC.HitInfo hit)
    {
        if(NPC.life>0)return;
        BattleEffects.Burst(NPC.Center,Accent,42,12);
        BattleEffects.Play("Victory",NPC.Center,.78f);
        BattleEffects.Kick(NPC.Center,8,1500);
    }

    public override void ModifyNPCLoot(NPCLoot loot)
    {
        loot.Add(ItemDropRule.Common(Spoil,1,3,5));
        loot.Add(ItemDropRule.Common(ModContent.ItemType<CeramiteBar>(),1,3,7));
    }

    public override void OnKill()
    {
        if (!Authority) return;
        BattleOrigin.Clear(master:NPC.whoAmI+1);
        Crusade.World.Victory(Seal,NPC.GetGlobalNPC<BattleOrigin>().Test);
    }
}
