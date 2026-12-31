using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Graphics;

// A one-shot cue, separate from the saved world flags. Loading a finished world
// or syncing the journal to a newly joined player must never replay it.
[Autoload(Side = ModSide.Client)]
public sealed class VictoryDisplay : ModSystem
{
    private const int Duration = 316;
    private int _clock;
    private bool _pending;
    private static readonly Color Gold = new(255, 213, 121);
    private static readonly Color Shadow = new(12, 14, 32);
    private static readonly Color Trim = new(139, 83, 57);

    internal static void Celebrate()
    {
        if (Main.dedServ || Main.gameMenu) return;
        var view = ModContent.GetInstance<VictoryDisplay>();
        view._clock = -68;
        view._pending = true;
    }

    public override void OnWorldUnload()
    {
        _pending = false;
        _clock = 0;
    }

    public override void PostUpdateEverything()
    {
        if (!_pending || Main.gameMenu || Main.gamePaused) return;
        // Give the boss death burst or the end-of-defence banner its own beat.
        if (_clock < 0 && (Main.LocalPlayer.dead || Crusade.World.Ending)) return;
        if (++_clock == 0)
            BattleEffects.Play("Honours", Main.LocalPlayer.Center, .7f, 0, 1);
        if (_clock >= Duration) _pending = false;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!_pending || _clock <= 0) return;
        int index = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (index >= 0) layers.Insert(index, new LegacyGameInterfaceLayer(
            "Warhammer40kMod: Victory standard", Draw, InterfaceScaleType.UI));
    }

    private bool Draw()
    {
        if (Main.gameMenu || Main.hideUI || Main.mapFullscreen || Main.playerInventory ||
            Main.LocalPlayer.dead || ModContent.GetInstance<ManualSystem>().Open ||
            ModContent.GetInstance<DebugPanelSystem>().Open) return true;
        SpriteBatch b = Main.spriteBatch;
        int width = (int)(Main.screenWidth / Main.UIScale);
        int height = (int)(Main.screenHeight / Main.UIScale);
        int x = width/2;
        int y = Math.Clamp(height/4, 140, 240);
        int half = Math.Min(216, x-14);
        if (half < 110) return true;
        float fade = MathHelper.Clamp(Math.Min(_clock/21f,(Duration-_clock)/30f),0,1);
        bool calm = BattleEffects.Reduced;
        if (!calm) y -= (int)(12*(1-fade));
        void Box(int dx, int dy, int w, int h, Color tint)
            => PanelInk.Fill(b,new Rectangle(x+dx,y+dy,w,h),tint*fade);

        Box(-half+7,-42,2*half-14,82,Shadow*.88f);
        Box(-half+3,-38,2*half-6,74,Shadow*.85f);
        Box(-half,-32,2*half,62,new Color(27,29,53));
        int rail = calm ? half-10 : (int)((half-10)*MathHelper.SmoothStep(0,1,fade));
        for(int side=-1; side<=1; side+=2)
        {
            int cap = side*rail;
            Box(-rail,side*36-1,rail*2,2,Trim);
            Box(-rail+7,side*36-1,2*rail-14,1,Gold);
            Box(cap-3,-5,6,10,Trim);
            Box(cap-5,-3,10,6,Gold);
            Box(cap-2,-2,4,4,Color.White);
            for(int i=0;i<3;i++)
                Box(side*(half-19-i*5)-1,-14+i*3,2,28-i*6,Gold*(.82f-i*.17f));
        }
        var flag = FieldArt.Get("Standard");
        const int center = 21;
        b.Draw(flag,new Vector2(x-half+49,y-32),null,Color.White*fade,0,
            new Vector2(flag.Width/2,0),1,SpriteEffects.None,0);
        int space = half*2-112;
        PanelInk.Text(b,Words.Text("Campaign.Held"),new Vector2(x+center,y-17),Gold*fade,space,1.16f);
        PanelInk.Text(b,Words.Text("Campaign.Honours"),new Vector2(x+center,y+5),
            new Color(213,226,252)*fade,space,.81f);
        int spacing = Math.Min(18, space/10);
        for (int i=0;i<9;i++)
        {
            int point = center+(i-4)*spacing;
            Color hue = i < 3 ? Crusade.Hue((Front)(i+1)) : Gold;
            bool lit = calm || _clock > 13 + i*6;
            Box(point-5,19,10,7,Shadow);
            Box(point-4,20,8,5,lit?hue:Color.DarkSlateGray);
            if (lit) Box(point-3,20,6,1,Color.White*.78f);
        }
        return true;
    }
}
