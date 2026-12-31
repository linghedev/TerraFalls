using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Bestiary;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Content.NPCs.Bosses;

public abstract class Vessel : ModNPC
{
    protected abstract Color Glow { get; }
    protected abstract bool Matches(NPC master);
    protected int Age => (int)NPC.ai[1];
    protected NPC Master
    {
        get
        {
            int index = NPC.GetGlobalNPC<BattleOrigin>().Master-1;
            if ((uint)index>=Main.maxNPCs) return null;
            NPC n = Main.npc[index];
            return n.active && Matches(n) ? n : null;
        }
    }

    protected void Body(int health,int defence,int width,int height)
    {
        NPC.width = width;
        NPC.height = height;
        NPC.lifeMax = health;
        NPC.defense = defence;
        NPC.damage = 0;
        NPC.npcSlots = .25f;
        NPC.noGravity = NPC.noTileCollide = NPC.lavaImmune = true;
        NPC.knockBackResist = 0;
        NPC.aiStyle = -1;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath6;
    }

    public override void SetBestiary(BestiaryDatabase database,BestiaryEntry entry)
        => entry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.Warhammer40kMod.Bestiary."+Name));

    public override void AI()
    {
        var master = Master;
        if (master==null)
        {
            if (Main.netMode!=NetmodeID.MultiplayerClient) BattleOrigin.Remove(NPC);
            return;
        }
        NPC.ai[1]++;
        Pulse(master);
        if (!Main.dedServ) Lighting.AddLight(NPC.Center,Glow.ToVector3()*.6f);
    }

    protected abstract void Pulse(NPC owner);

    public override void DrawEffects(ref Color drawColor) => drawColor = Color.Lerp(drawColor, Color.White, .61f);

    public override void PostDraw(SpriteBatch batch,Vector2 screenPos,Color color)
    {
        if (NPC.IsABestiaryIconDummy || Master == null) return;
        var end = Master.Center;
        BattleEffects.Line(NPC.Center,end,Glow*.33f,2);
        BattleEffects.Ring(NPC.Center,26+2*MathF.Sin(Age*.075f),Glow*.76f,2,16);
        var dot = Vector2.Lerp(NPC.Center,end,(Age%62)/62f);
        BattleEffects.Beam(dot-Vector2.UnitY*2,dot+Vector2.UnitY*2,Glow,4);
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (NPC.life>0) return;
        BattleEffects.Play("Shield",NPC.Center,.5f);
        BattleEffects.Burst(NPC.Center,Glow,21,7);
    }
}

public sealed class ReanimationOrb : Vessel
{
    protected override Color Glow => Color.GreenYellow;
    protected override bool Matches(NPC master) => master.ModNPC is NecronOverlord;
    public override void SetDefaults() => Body(775,10,38,38);
    protected override void Pulse(NPC owner)
    {
        float t = Age*.023f;
        Vector2 offset = new(MathF.Cos(t)*137,-58 + MathF.Sin(t)*70);
        NPC.Center = owner.Center+offset;
        NPC.rotation = MathF.Sin(t)*.3f;
    }
}

public sealed class BlightBud : Vessel
{
    protected override Color Glow => Color.YellowGreen;
    protected override bool Matches(NPC master) => master.ModNPC is GreatUncleanOne;
    public override void SetDefaults() => Body(245,7,38,43);

    protected override void Pulse(NPC owner)
    {
        NPC.scale = 1f+.09f*MathF.Sin(Age*.16f);
        if (Age>=240 && Main.netMode!=NetmodeID.MultiplayerClient)
        {
            int hp = Math.Min((int)(owner.lifeMax*.047f),owner.lifeMax-owner.life);
            if (hp>0)
            {
                owner.life += hp;
                owner.HealEffect(hp);
                owner.netUpdate = true;
            }
            BattleOrigin.Remove(NPC);
        }
    }

    public override void PostDraw(SpriteBatch batch,Vector2 screenPos,Color color)
    {
        base.PostDraw(batch,screenPos,color);
        if (NPC.IsABestiaryIconDummy) return;
        BattleEffects.Ring(NPC.Center,32,Color.Gold,3,27,-MathHelper.PiOver2,Math.Min(1,Age/240f)*MathHelper.TwoPi);
    }
}

public sealed class MirrorShard : Vessel
{
    protected override Color Glow => Color.Aqua;
    protected override bool Matches(NPC master) => master.ModNPC is LordOfChange;
    public override void SetDefaults() => Body(285,8,44,42);
    protected override void Pulse(NPC owner)
    {
        var scene = Common.Chapters.ChapterWorld.World;
        bool chapter = scene.IsMirror(NPC);
        // Reserve mirrors as beam targets during the brief aiming window.
        // A sentry cannot silently destroy the player's chosen counter.
        NPC.dontTakeDamage = chapter && scene.Scene.GazeTick is > 0 and <= 121;
        if (chapter && (scene.Away != 0 || scene.Scene.Breach > 0))
        {
            NPC.ai[1]--;
            return;
        }
        NPC.Center = new Vector2(NPC.Center.X,NPC.Center.Y+MathF.Sin(Age*.043f)*.4f);
        if (Age%78==44 && owner.HasValidTarget)
        {
            var v=(Main.player[owner.target].Center-NPC.Center).SafeNormalize(Vector2.UnitY);
            HostileVolley.Fire(NPC,NPC.Center,v*5.1f,Payload.Prism,19,2,.21f);
        }
        if (Age>283 && !NPC.dontTakeDamage && Main.netMode!=NetmodeID.MultiplayerClient) BattleOrigin.Remove(NPC);
    }

    public override bool PreDraw(SpriteBatch batch,Vector2 screenPos,Color color)
    {
        var caster=Master;
        if (NPC.IsABestiaryIconDummy || caster==null) return true;
        var texture=TextureAssets.Npc[caster.type].Value;
        batch.Draw(texture,NPC.Center-screenPos,caster.frame,new Color(91,167,255,84)*.65f,0,
            caster.frame.Size()*.5f,caster.scale*.8f,caster.direction>0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None,0);
        return true;
    }
}
