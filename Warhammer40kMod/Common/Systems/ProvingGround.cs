using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Content.Buffs;
using Warhammer40kMod.Content.NPCs.Chaos;

namespace Warhammer40kMod.Common.Systems;

public enum Drill : byte { Split, Straight, Pink }

// Local target practice. The platforms are holograms. No tiles, time,
// inventory, ambient enemies or unrelated projectiles are reset.
public sealed class ProvingGround : ModSystem
{
    internal static ProvingGround Range => ModContent.GetInstance<ProvingGround>();
    public int Trial { get; private set; }
    public Vector2 Anchor { get; private set; }
    public Vector2 Sight => Anchor + (Mode == Drill.Pink ? new Vector2(388,-18) : new Vector2(406,-94));
    public Drill Mode { get; private set; }
    public bool Waiting { get; private set; }
    private bool _anchored;
    private int _serial, _life, _pause, _pinkDelay;
    private static readonly Vector2[] Posts = [new(347,-155), new(461,-26)];

    public override void ClearWorld()
    {
        _anchored = Waiting = false;
        _serial = Trial = _life = _pause = 0;
        Anchor = default;
        Mode = Drill.Split;
    }

    internal static void Vent(Player p)
    {
        var state = p.GetModPlayer<WarhammerPlayer>();
        state.PlasmaHeat = state.HeatDecayDelay = 0;
        state.PlasmaOverheated = false;
        p.ClearBuff(ModContent.BuffType<PlasmaOverheat>());
    }

    internal void Stop(bool forget=true)
    {
        if (Trial != 0) BattleOrigin.Clear(trial:Trial);
        Trial = _life = _pause = 0;
        Waiting = false;
        if (forget) _anchored = false;
    }

    internal void Replay(Drill mode, bool move = false)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || Main.gameMenu) return;
        var p = Main.LocalPlayer;
        if (p.dead || p.ghost || p.mount.Active || p.GetModPlayer<WalkerPilot>().Model != Order.None ||
            p.gravDir != 1 || p.grappling[0] != -1 || Crusade.World.Active || Chapters.ChapterWorld.World.Active || Ascension.Conquest.NewBattle)
        {
            Words.Tell(p,"Range.Mount",Color.Orange);
            return;
        }
        bool here = move || !_anchored || p.Bottom.DistanceSQ(Anchor)>640*640;
        var start = here ? p.Bottom : Anchor;
        bool Free(Vector2 foot, int w, int h)
        {
            var box = foot-new Vector2(w/2f,h);
            return WorldGen.InWorld((int)foot.X/16,(int)foot.Y/16,18) &&
                !Collision.SolidCollision(box,w,h) && !Collision.LavaCollision(box,w,h);
        }
        if (!Free(start,p.width,p.height) ||
            mode!=Drill.Pink && (!Free(start+Posts[0],58,47) || !Free(start+Posts[1],58,47)) ||
            mode==Drill.Pink && !Free(start+Vector2.UnitX*388,40,47) ||
            !Collision.CanHitLine(start-Vector2.UnitY*28,1,1,start+new Vector2(388,-25),1,1) ||
            mode!=Drill.Pink && !Collision.CanHitLine(start-Vector2.UnitY*28,1,1,start+Posts[0]-Vector2.UnitY*16,1,1))
        {
            Words.Tell(p,"Range.Clear",Color.Orange);
            return;
        }
        Stop(false);
        Mode = mode;
        Anchor = start;
        _anchored = Waiting = true;
        Trial = ++_serial;
        _life = 3600;
        _pinkDelay = 0;
        p.Bottom = Anchor;
        p.fallStart = (int)Anchor.Y/16;
        p.velocity = Vector2.Zero;
        p.ChangeDir(1);
        Vent(p);
        for (int i=0;i<(mode == Drill.Pink ? 1 : 2);i++)
        {
            bool pink = mode == Drill.Pink;
            Vector2 at = start+(pink?new Vector2(388,0):Posts[i]);
            int type = pink ? ModContent.NPCType<TzeentchPinkHorror>() : ModContent.NPCType<TzeentchBlueHorror>();
            int id = NPC.NewNPC(p.GetSource_Misc("wh40k_spawn"),(int)at.X,(int)at.Y,type);
            if (id >= Main.maxNPCs)
            {
                Stop(false);
                Words.Tell(p,"Range.Space",Color.Orange);
                return;
            }
            var n = Main.npc[id];
            var tag = n.GetGlobalNPC<BattleOrigin>();
            tag.Trial = Trial;
            tag.Slot = i;
            n.Bottom = at;
            n.velocity = Vector2.Zero;
            n.direction = n.spriteDirection = -1;
            n.target = p.whoAmI;
            n.value = 0;
        }
        Words.Tell(p,"Range."+mode,Color.LightCyan);
    }

    internal bool Register(Projectile shot, ShotOrigin mark)
    {
        if (Trial==0 || shot.owner!=Main.myPlayer || Main.netMode!=NetmodeID.SinglePlayer ||
            shot.DistanceSQ(Anchor)>160*160) return false;
        mark.Trial = Trial;
        mark.Test = true;
        // Let the player soften a full-health Pink Horror with normal shots.
        // Only the overcharge releases it, after one bolt's flight time.
        if (Waiting && Mode==Drill.Pink)
        {
            if (shot.ai[0]==0) return true;
            _pinkDelay = 24;
        }
        Waiting = false;
        _life = Math.Min(480,_life);
        return true;
    }

    internal bool Hold(NPC n, BattleOrigin tag)
    {
        if (Trial == 0 || tag.Trial != Trial) return false;
        if (Mode==Drill.Pink && n.ModNPC is not TzeentchPinkHorror) return false;
        // The pink target finishes its cast on the ground. Its offspring
        // get their normal jump immediately, even if this shot is critical.
        if (!Waiting && (_pinkDelay<=0 || n.ModNPC is not TzeentchPinkHorror)) return false;
        n.velocity = Vector2.Zero;
        n.Bottom = Anchor + (Mode==Drill.Pink ? new Vector2(388,0) : Posts[tag.Slot]);
        n.noGravity = true;
        n.timeLeft = 480;
        n.direction = n.spriteDirection = -1;
        return true;
    }

    internal void Platform(NPC n, BattleOrigin tag)
    {
        if (Trial==0 || tag.Trial!=Trial) return;
        n.noGravity = false;
        if (Mode==Drill.Pink || n.velocity.Y<0) return;
        var at=Anchor+Posts[tag.Slot];
        if (Math.Abs(n.Bottom.X-at.X)>58 || n.Bottom.Y > at.Y+6 || n.Bottom.Y+n.velocity.Y < at.Y) return;
        n.Bottom = new Vector2(n.Bottom.X,at.Y);
        n.velocity.Y = 0;
    }

    public override void PostUpdateEverything()
    {
        if (Trial==0 || Main.netMode!=NetmodeID.SinglePlayer) return;
        var p = Main.LocalPlayer;
        if (p.dead || p.DistanceSQ(Anchor)>900*900 || --_life==0) { Stop(false); return; }
        if (_pinkDelay > 0) _pinkDelay--;
        int count = 0;
        foreach (var n in Main.ActiveNPCs)
            if (n.GetGlobalNPC<BattleOrigin>().Trial==Trial)
            {
                count++;
                if (Mode==Drill.Pink && n.ModNPC is TzeentchBlueHorror)
                {
                    Waiting=false;
                    _life=Math.Min(_life,480);
                }
            }
        if (count == 0 && ++_pause>73) { Stop(false); return; }
        Lighting.AddLight(Anchor-new Vector2(29,28),new Vector3(.79f,.45f,.19f));
        if (Mode != Drill.Pink)
            foreach (var v in Posts) Lighting.AddLight(Anchor+v-Vector2.UnitY*8,.16f,.52f,.77f);
    }

    public override void PostDrawTiles()
    {
        if (Trial==0 || Main.gameMenu || Main.netMode!=NetmodeID.SinglePlayer) return;
        var sb = Main.spriteBatch;
        sb.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp,DepthStencilState.None,
            RasterizerState.CullNone,null,Main.GameViewMatrix.TransformationMatrix);
        try
        {
            Vector2 lamp = Anchor - Vector2.UnitX*29;
            BattleEffects.Line(lamp,lamp-Vector2.UnitY*28,new Color(43,32,45),6);
            BattleEffects.Line(lamp-Vector2.UnitY*22,lamp-Vector2.UnitY*32,Color.Goldenrod,10);
            BattleEffects.Line(lamp-Vector2.UnitY*23,lamp-Vector2.UnitY*31,Color.LightYellow,6);
            if (Mode!=Drill.Pink)
            {
                foreach (var v in Posts)
                {
                    Vector2 a=Anchor+v;
                    var from = a-new Vector2(54,-4);
                    BattleEffects.Line(from,from+Vector2.UnitX*108,new Color(13,20,48),9);
                    for (int i=0;i<7;i++)
                    {
                        var start = from+new Vector2(16*i,1);
                        BattleEffects.Line(start,start+Vector2.UnitX*12,new Color(61,123,168),5);
                    }
                    BattleEffects.Line(from-Vector2.UnitY*3,from+new Vector2(108,-3),Color.Cyan,2);
                }
            }
            if (Waiting)
                BattleEffects.Sight(Sight,15,Mode==Drill.Straight?Color.Gold:Color.Cyan,Main.GameUpdateCount*.015f);
        }
        finally { sb.End(); }
    }
}
