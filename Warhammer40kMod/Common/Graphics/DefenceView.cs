using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Graphics;

[Autoload(Side=ModSide.Client)]
public sealed class DefenceView : ModSystem
{
    private readonly List<Vector2> _props = new();
    private ushort _stamp;
    private int _hp;
    private float _arrival;

    public override void OnWorldUnload()
    {
        _props.Clear();
        _stamp = 0;
        _arrival = 0;
        TheatreSky.Clear();
    }

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (TheatreSky.Intensity <= 0 || Main.gameMenu || !BattleEffects.Options.ShowBattleSky) return;
        float k = TheatreSky.Intensity;
        var color = TheatreSky.Current switch
        {
            Front.Dynasty => new Color(37,119,110),
            Front.Hive => new Color(182,81,98),
            _ => new Color(110,64,162)
        };
        tileColor = Color.Lerp(tileColor,Color.Lerp(color,Color.White,.38f),.24f*k);
        backgroundColor = Color.Lerp(backgroundColor,color,.53f*k);
    }

    private static bool Nearby(Crusade war) => war.Theatre != Front.None &&
        Main.LocalPlayer.DistanceSQ(war.Beacon) < 2400*2400;

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu) return;
        if (TheatreSky.Preview > 0) TheatreSky.Preview--;
        var w = Crusade.World;
        if (!Nearby(w)) { _arrival = 0; return; }
        if (w.Serial != _stamp)
        {
            _stamp = w.Serial;
            _props.Clear();
            _hp = w.Integrity;
            int[] placements = w.Theatre == Front.Rift
                ? [-805,-397,426,777] : [-730,-453,-270,290,445,693];
            foreach (int offset in placements)
                if (Crusade.Ground(w.Beacon + new Vector2(offset,0), out var floor, 46, 76))
                    _props.Add(floor);
        }
        if (w.Integrity < _hp)
        {
            BattleEffects.Sparks(w.Beacon - Vector2.UnitY*39, DustID.Torch, 14, 4);
            if (Main.netMode==NetmodeID.MultiplayerClient) BattleEffects.Play("Alarm",w.Beacon,.32f);
        }
        _hp = w.Integrity;
        _arrival = MathHelper.Clamp(_arrival + (w.Ending ? -.006f : .012f),0,1);
        Vector2 lamp = w.Beacon - Vector2.UnitY * 60;
        Lighting.AddLight(lamp, 1.1f,.72f,.26f);
        if (!BattleEffects.Options.ShowBattleSky) return;
        if (w.Theatre == Front.Dynasty && w.Stage == AssaultPhase.Rally && w.Timer%60==0)
            BattleEffects.Kick(w.Beacon,5,1250);
        foreach (Vector2 floor in _props)
        {
            if (Main.LocalPlayer.DistanceSQ(floor)>1040*1040) continue;
            var tint = Crusade.Hue(w.Theatre);
            Vector2 pos = floor - Vector2.UnitY * 31;
            Lighting.AddLight(pos,tint.ToVector3() * (_arrival*.65f));
            if (Main.GameUpdateCount % 22 != 0 || BattleEffects.Reduced) continue;
            var d = Dust.NewDustPerfect(pos+Main.rand.NextVector2Circular(23,10),DustID.TintableDustLighted,
                new Vector2(Main.rand.NextFloat(-.47f,.47f),-1.64f),60,tint,1.25f);
            d.noGravity = true;
        }
    }

    private static void GroundSprite(string name, Vector2 floor, Color tint, float size, float height = 1)
    {
        var t = FieldArt.Get(name);
        Main.spriteBatch.Draw(t,(floor-Main.screenPosition).Floor(),null,tint,0,
            new Vector2(t.Width*.5f,t.Height),new Vector2(size,size*height),SpriteEffects.None,0);
    }

    public override void PostDrawTiles()
    {
        var w = Crusade.World;
        if (Main.gameMenu || !Nearby(w)) return;
        var sb = Main.spriteBatch;
        sb.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp,DepthStencilState.None,
            RasterizerState.CullNone,null,Main.GameViewMatrix.TransformationMatrix);
        try
        {
            float time = Main.GameUpdateCount%100000 * .048f;
            Vector2 b = w.Beacon;
            Color hue = Crusade.Hue(w.Theatre);
            if (BattleEffects.Options.ShowBattleSky)
            {
                int i=0;
                foreach (var loc in _props)
                {
                    i++;
                    Color tint = Color.Lerp(Lighting.GetColor(loc.ToTileCoordinates()),Color.White,.41f)*_arrival;
                    if (w.Theatre==Front.Rift)
                        GroundSprite("Wound",loc-new Vector2(0,6+MathF.Sin(time+i)*3),tint*.67f,
                            .57f+.13f*MathF.Cos(i*2.5f),Math.Max(.01f,_arrival));
                    else if (w.Theatre==Front.Dynasty)
                        GroundSprite("Pylon",loc,tint,i%3==0?.89f:1.12f,Math.Max(.01f,_arrival));
                    else GroundSprite("SporeNest",loc,tint,i%3==0?1.18f:.86f,Math.Max(.01f,_arrival));
                }
            }
            GroundSprite("Relay",b,Color.White*_arrival,1);
            var lamp = b - Vector2.UnitY*60;
            float pulse = MathF.Sin(time*1.5f);
            BattleEffects.Ring(lamp,12+pulse*2,Color.Gold*(.68f*_arrival),2,16);
            BattleEffects.Line(b-new Vector2(72,3),b+new Vector2(72,-3),Color.Gold*(.48f*_arrival),2);
            if (w.Active)
            {
                var left = lamp-new Vector2(24,21);
                BattleEffects.Line(left-Vector2.UnitX*2,left+Vector2.UnitX*50,new Color(15,15,31),8);
                BattleEffects.Line(left,left+Vector2.UnitX*(48*w.Integrity/100f),
                    w.Integrity>45?Color.LightGreen:Color.OrangeRed,4);
                if (w.Stage==AssaultPhase.Rally)
                {
                    for(int j=0;j<3;j++)
                        BattleEffects.Ring(lamp,17+(time*14+j*17)%56,hue*.47f,1.7f,24);
                }
            }
        }
        finally { sb.End(); }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int at = layers.FindIndex(l => l.Name=="Vanilla: Mouse Text");
        if(at>=0)layers.Insert(at,new LegacyGameInterfaceLayer("Warhammer40kMod: Relay defence",DrawHud,InterfaceScaleType.UI));
    }

    private static bool DrawHud()
    {
        Crusade w = Crusade.World;
        if (Main.gameMenu || Main.hideUI || Main.playerInventory || !Nearby(w)) return true;
        int sec = (w.Timer+59)/60;
        string status = w.Active && Main.LocalPlayer.DistanceSQ(w.Beacon)>Crusade.Radius*Crusade.Radius
            ? DefenceMap.Bearing(w) : w.Stage switch
        {
            AssaultPhase.Fighting => Words.Text("HUD.Enemies",w.Remaining,sec),
            AssaultPhase.Rally => Words.Text("HUD.Rally",sec),
            AssaultPhase.Break => Words.Text("HUD.Break",sec),
            AssaultPhase.Won => Words.Text("HUD.Won"),
            _ => Words.Text("HUD.Lost")
        };
        string title = Words.Text("HUD."+w.Theatre)+"   "+w.Wave+"/3";
        int wide = (int)(Main.screenWidth/Main.UIScale);
        int width = Math.Min(346,Math.Max(246,wide-310));
        int x = Math.Max(10,Math.Min((wide-width)/2,wide-width-276)), y = wide<1410 ? 78 : 18;
        var sb = Main.spriteBatch;
        PanelInk.Frame(sb,new Rectangle(x,y,width,51),Crusade.Hue(w.Theatre));
        PanelInk.Text(sb,title,new Vector2(x+width*.26f,y+18),Crusade.Hue(w.Theatre),width*.48f,.84f);
        PanelInk.Text(sb,status,new Vector2(x+width*.75f,y+18),Color.White,width*.47f,.8f);
        PanelInk.Bar(sb,new Rectangle(x+12,y+33,width-72,8),w.Integrity/100f,
            w.Integrity<40?Color.OrangeRed:Color.LimeGreen);
        PanelInk.Text(sb,w.Integrity+"%",new Vector2(x+width-32,y+36),Color.White,49,.74f);
        return true;
    }
}

internal static class PanelInk
{
    internal static void Fill(SpriteBatch b,Rectangle rect,Color color)
    {
        if (rect.Width>0 && rect.Height>0) b.Draw(TextureAssets.MagicPixel.Value,rect,color);
    }
    internal static void Frame(SpriteBatch b, Rectangle r, Color accent)
    {
        Fill(b,r,new Color(10,11,26,235));
        r.Inflate(-2,-2);
        Fill(b,r,new Color(29,36,58,243));
        Fill(b,new Rectangle(r.X+2,r.Y,r.Width-4,2),accent*.8f);
        Fill(b,new Rectangle(r.X,r.Y,3,6),accent);
        Fill(b,new Rectangle(r.Right-3,r.Y,3,6),accent);
    }
    internal static void Text(SpriteBatch b,string label,Vector2 center,Color c,float maxWidth,float size=1)
    {
        var m = FontAssets.MouseText.Value.MeasureString(label);
        float scale = Math.Min(size,maxWidth/Math.Max(1,m.X));
        // Utility text anchors to the line box. Correct for the font descender.
        Utils.DrawBorderString(b,label,center+Vector2.UnitY*(6*scale),c,scale,.5f,.5f);
    }
    internal static void Bar(SpriteBatch b,Rectangle rect,float amount,Color c)
    {
        Fill(b,rect,new Color(10,11,25));
        rect.Inflate(-1,-1);
        rect.Width=(int)(rect.Width*Math.Clamp(amount,0,1));
        Fill(b,rect,c);
        Fill(b,new Rectangle(rect.X,rect.Y,rect.Width,2),Color.White*.32f);
    }
}
