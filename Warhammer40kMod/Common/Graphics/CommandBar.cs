using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.NPCs.Bosses;

namespace Warhammer40kMod.Common.Graphics;

// Follow the active vanilla boss bar, including user-selected styles and UI scale.
// This overlay only reads the same AI state that drives the attack in the world.
[Autoload(Side = ModSide.Client)]
public sealed class CommandBar : GlobalBossBar
{
    public override bool PreDraw(SpriteBatch b, NPC npc, ref BossBarDrawParams data)
    {
        if (npc?.ModNPC is Commander && BattleEffects.Options.ShowBossCues &&
            Main.screenWidth/Main.UIScale < 1320 && Main.screenHeight/Main.UIScale >= 540 &&
            data.BarCenter.Y > Main.screenHeight/Main.UIScale-85)
        {
            // Leave two lines for the attack and summoning messages at narrow widths.
            data.BarCenter.Y -= 46;
        }
        return true;
    }

    public override void PostDraw(SpriteBatch b, NPC npc, BossBarDrawParams data)
    {
        if (npc?.ModNPC is not Commander boss || !BattleEffects.Options.ShowBossCues ||
            Main.hideUI || Main.gameMenu || Main.mapFullscreen || Main.playerInventory || Main.drawingPlayerChat) return;
        var bar = data.BarCenter;
        int w = Math.Min(412,(int)(Main.screenWidth/Main.UIScale)-20);
        if (w < 220) return;
        int x = (int)bar.X-w/2;
        int y = (int)bar.Y-58;
        if (y < 5) y = (int)bar.Y+29;
        var accent = Color.Lerp(boss.BannerColor,Color.White,.20f);
        var plain = new Color(211,222,231);
        var cue = boss.Preparing ? new Color(255,220,120) : boss.Charge>0 ? accent : plain;
        var chapter = Chapters.ChapterWorld.World;
        bool broken = chapter.Scene.Breach > 0 && chapter.Commander == npc;
        if (broken) cue = accent = new Color(145, 242, 219);
        PanelInk.Frame(b,new Rectangle(x,y,w,33),accent);
        for (int i=0;i<3;i++)
        {
            var mark = new Rectangle(x+12+i*8,y+10,6,12);
            PanelInk.Fill(b,mark,i<=boss.Phase ? accent : new Color(62,75,97));
        }
        int half = (w-46)/2;
        PanelInk.Text(b,npc.TypeName,new Vector2(x+40+half*.5f,y+15),plain,half-8,.76f);
        PanelInk.Fill(b,new Rectangle(x+40+half,y+9,2,12),accent*.63f);
        PanelInk.Text(b,Words.Text(broken ? "Chapters.Broken" : "BossCues."+boss.Cue),new Vector2(x+40+half*1.5f,y+15),cue,half-8,.77f);
        int fill = (int)((w-8)*MathHelper.Clamp(broken ? chapter.Scene.Breach / (float)Chapters.ChapterWorld.Reprieve : boss.Charge,0,1));
        PanelInk.Fill(b,new Rectangle(x+4,y+27,fill,3),cue);
    }
}
