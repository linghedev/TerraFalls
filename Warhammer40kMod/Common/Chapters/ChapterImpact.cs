using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Chapters;

internal static class ChapterImpact
{
    // The little field reader scans the wearer's actual three armor slots.
    // It is entirely diegetic. Inventory, aim and movement remain available.
    internal static void Inspection(SpriteBatch b, in ChapterScene s)
    {
        if (s.Phase != Act.Omen || s.Tick >= 206 || Main.playerInventory) return;
        var p = Main.LocalPlayer;
        if (!ChapterWorld.World.Nearby(p) || p.dead || p.mount.Active) return;
        int t = s.Tick;
        float k = Math.Clamp((206 - t) / 42f, 0, 1) * Math.Min(1, t / 21f);
        if (k < .02f) return;
        Vector2 foot = EngineEffects.Snap2(p.Bottom);
        int dir = p.direction >= 0 ? 1 : -1;
        Vector2 at = foot + new Vector2(dir * 80, -62);
        float trouble = Math.Clamp((t - 112) / 54f, 0, 1);
        var teal = Color.Lerp(new Color(120,232,227), new Color(231,122,246),trouble);
        var bronze = new Color(229,175,94);
        var black = new Color(10,16,31);
        var source = foot + new Vector2(dir * 16, -27);
        if (!BattleEffects.Reduced && t is 146 or 147 or 171 or 172)
            at.X += dir * 6;
        BattleEffects.Line(source, at + new Vector2(-dir*46,17), teal * (.85f*k), 2);
        EngineEffects.PixelBox(source, 6, 4, bronze*k);
        EngineEffects.PixelBox(at, 100, 40, black*(.9f*k));
        EngineEffects.PixelBox(at, 96, 36, new Color(26,52,66)*(.77f*k));
        for (int side=-1; side<=1; side+=2)
        {
            EngineEffects.PixelBox(at+new Vector2(0,side*18), 92, 2, teal * (.7f*k));
            for (int y=-1; y<=1; y+=2)
            {
                EngineEffects.PixelBox(at+new Vector2(48*side,12*y), 2, 12, bronze*k);
                EngineEffects.PixelBox(at+new Vector2(43*side,18*y), 10, 2, bronze*k);
            }
        }
        for (int i=0;i<3;i++)
        {
            var center = at + Vector2.UnitX * ((i-1) * 30);
            Item item = p.armor[i];
            EngineEffects.PixelBox(center, 26, 26, black*(k*.75f));
            if (item == null || item.IsAir || item.ModItem?.Mod != ChapterWorld.World.Mod)
            {
                // Small unfilled brackets for an empty or non-mod slot.
                EngineEffects.PixelBox(center,12,2,teal*(k*.6f));
                if (item != null && !item.IsAir)
                    EngineEffects.PixelBox(center,2,12,teal*(k*.6f));
                continue;
            }
            Texture2D tex = TextureAssets.Item[item.type].Value;
            if (tex == null || tex.IsDisposed) continue;
            float z = Math.Min(1,24f / Math.Max(tex.Width,tex.Height));
            float lit = Math.Clamp((t - 6 - i * 11) / 8f,0,1);
            b.Draw(tex, center - Main.screenPosition, null,
                Color.Lerp(teal,Color.White,lit) * (k * (.38f+.62f*lit)),0,tex.Size()*.5f,z,SpriteEffects.None,0);
            EngineEffects.PixelBox(center + Vector2.UnitY*14, 14,2,teal*(lit*k));
        }
        float scan = t < 92 ? (t%46)/45f : (t%18)/17f;
        EngineEffects.PixelBox(at + Vector2.UnitX * (int)(scan*90-45), 2, 32, teal*(.6f*k));
        int lineY = (int)(-p.height + p.height * scan);
        EngineEffects.PixelBox(foot + Vector2.UnitY*lineY, 40,2,teal*(k*.74f));
    }

    // Cut wedges of light between chunks of masonry or splintered chitin.
    // Each layer has a distinct lifetime so the initial flash, the moving
    // front and the last embers read separately even with reduced flashes.
    internal static void Break(Vector2 point, int age, bool earth, float scale = 1f)
    {
        if (age < 0 || age >= 58) return;
        if (Math.Abs(point.X-Main.screenPosition.X-Main.screenWidth*.5f) > Main.screenWidth*.5f+340) return;
        float t = age / 58f;
        float flight = 1 - (1-t)*(1-t)*(1-t);
        float k = (1-t) * (1-t);
        float hot = Math.Clamp(1 - age / 28f, 0, 1);
        var orange = earth ? new Color(228,78,107) : new Color(255,161,70);
        var core = earth ? new Color(255,196,147) : new Color(255,238,195);
        var prism = earth ? new Color(239,96,174) : new Color(199,142,255);
        var ash = earth ? new Color(64,27,55) : new Color(55,40,70);
        var edge = new Color(25,18,38);
        float radius = scale * (19 + flight*155);
        float flash = BattleEffects.Flash;
        int count = BattleEffects.Reduced ? 13 : 23;
        float yScale = earth ? .35f : 1;
        EngineEffects.GroundEllipse(point, radius*1.14f, radius*yScale, prism*(k*.54f), 2 + k*3, 32);
        if (hot > 0)
        {
            EngineEffects.GroundEllipse(point,radius*.88f, radius*.88f*yScale, core*(hot*.76f), 2, 24);
            EngineEffects.PixelBeam(point-Vector2.UnitX*(radius*1.34f), point+Vector2.UnitX*(radius*1.34f),
                prism,core,4 + 8*hot,.76f*hot*flash);
        }
        for (int j=0;j<count;j++)
        {
            float u = (j+.42f)/count;
            float r = ((j*47+13)%29)/29f;
            float a = (earth ? -MathHelper.Pi+u*MathHelper.Pi : u*MathHelper.TwoPi) + (r-.5f)*.13f;
            Vector2 dir = a.ToRotationVector2();
            float f = .58f+.74f*r;
            float reach = radius*f;
            if (hot > 0 && j%3 != 1)
            {
                Vector2 start = point + dir*reach*(1-hot)*.72f;
                Vector2 end = point + dir*reach;
                EngineEffects.PixelBeam(start,end, j%4==0 ? prism : orange,core, (3 + r*7)*scale, hot*.94f*flash);
                EngineEffects.PixelBox(end,4,4,core*hot);
            }
            float gravity = t*t * (earth ? 148 : 218);
            var p = point + dir*reach + new Vector2((earth?0:28)*t,gravity - t*66);
            if (earth && p.Y > point.Y+3) continue;
            float alpha = 1 - Math.Clamp((t-.52f)*2.1f,0,1);
            int sz = 2*(int)(1 + scale*(1+r*2));
            if (j%3 == 1)
            {
                EngineEffects.PixelBox(p, sz+4, sz+2, edge*alpha);
                EngineEffects.PixelBox(p, sz, sz, ash*alpha);
                EngineEffects.PixelBox(p-Vector2.UnitY*(sz*.5f),sz,2,orange*(alpha*.82f));
            }
            else
            {
                Vector2 tail = p-dir*(3+9*k);
                BattleEffects.Line(tail, p, orange*(k*.75f), 2);
                EngineEffects.PixelBox(p,4,2,core*alpha);
            }
        }
        if (hot > 0)
        {
            var flare = new Color(core.R, core.G, core.B, 0);
            float size = scale*(10+hot*18);
            for (int i=-6; i<=6; i++)
            {
                int width = (int)(size*(1-Math.Abs(i)/7f))*2;
                EngineEffects.PixelBox(point+Vector2.UnitY*i*4, width,4,flare*(flash*hot*.68f));
            }
        }
    }
}
