using System;
using System.Collections.Generic;
using BitOperations = System.Numerics.BitOperations;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Vector2 = Microsoft.Xna.Framework.Vector2;

namespace Warhammer40kMod.Common.UI;

[Autoload(Side=ModSide.Client)]
public sealed class ManualSystem : ModSystem
{
    private UserInterface _ui;
    private GameTime _time;
    internal int Page;
    private int _welcome;
    internal bool Open => _ui?.CurrentState!=null;
    internal void Close() => _ui?.SetState(null);

    public override void Load() => _ui = new UserInterface();

    internal void Toggle()
    {
        if (Main.gameMenu || Main.LocalPlayer.dead) return;
        if (Open) { Close(); return; }
        Ascension.WarAtlas.Close();
        ModContent.GetInstance<DebugPanelSystem>()?.Close();
        LegionDebugApi.CloseUi();
        _ui.SetState(new ManualPage(this));
    }

    internal void OpenPage(int page)
    {
        if (Main.gameMenu || Main.LocalPlayer.dead) return;
        Page = Math.Clamp(page, 0, ManualPage.PageCount - 1);
        Ascension.WarAtlas.Close();
        ModContent.GetInstance<DebugPanelSystem>()?.Close();
        LegionDebugApi.CloseUi();
        _ui.SetState(new ManualPage(this));
    }

    public override void OnWorldLoad() => _welcome = 330;
    public override void OnWorldUnload() { Close(); Page=0; _welcome=0; }

    public override void PostUpdateEverything()
    {
        if (_welcome<=0 || Main.gameMenu || !Main.LocalPlayer.active) return;
        if (!BattleEffects.Options.ShowCampaignGuide || Main.LocalPlayer.dead || Open || Ascension.WarAtlas.Visible ||
            ModContent.GetInstance<DebugPanelSystem>().Open || TheatreSky.CommanderIndex>=0)
        {
            _welcome = 0;
            return;
        }
        if (_welcome == 330 && (Crusade.World.Active || Crusade.World.DuskArmed))
        {
            Main.NewText(Words.Text("HUD.Return", DefenceMap.Bearing(Crusade.World)), Color.Gold);
            _welcome = 0;
            return;
        }
        _welcome--;
    }

    private bool Welcome()
    {
        if (_welcome<=0 || Main.hideUI || Main.gameMenu || Main.playerInventory || Main.mapFullscreen ||
            Main.drawingPlayerChat || Main.LocalPlayer.dead || Crusade.World.Theatre!=Front.None ||
            Main.LocalPlayer.HeldItem.ModItem is Content.Items.Weapons.PlasmaGun) return true;
        int screen = (int)(Main.screenWidth/Main.UIScale);
        float width = Math.Min(546,screen-70);
        var point = new Vector2(screen/2,screen<1200 ? 140 : 96);
        float opacity = MathHelper.Clamp(Math.Min(330-_welcome,_welcome)/18f,0,1);
        PanelInk.Text(Main.spriteBatch,Words.Text("Ascension.Core.Welcome",Ascension.AtlasKey.Label),point,Color.Gold*opacity,width,.78f);
        return true;
    }

    public override void UpdateUI(GameTime gameTime)
    {
        if (!Open) return;
        if (Main.gameMenu || Main.hideUI || Main.LocalPlayer.dead || Main.mapFullscreen ||
            (!Main.drawingPlayerChat && Main.keyState.IsKeyDown(Keys.Escape)&&Main.oldKeyState.IsKeyUp(Keys.Escape)))
        {
            Close();
            return;
        }
        _time=gameTime;
        _ui.Update(gameTime);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int i=layers.FindIndex(l=>l.Name=="Vanilla: Mouse Text");
        if (!Open && _welcome>0 && i>=0)
            layers.Insert(i,new LegacyGameInterfaceLayer("Warhammer40kMod: Field manual tip",Welcome,InterfaceScaleType.UI));
        if (!Open || _time==null) return;
        layers.Insert(FieldPage.OverlayIndex(layers),new LegacyGameInterfaceLayer("Warhammer40kMod: Field manual",()=>
        {
            _ui.Draw(Main.spriteBatch,_time);
            return true;
        },InterfaceScaleType.UI));
    }
}

internal sealed class ManualPage(ManualSystem owner) : FieldPage
{
    internal const int PageCount = 9;
    internal const int ChaptersPageIndex = 8;
    private const float BaseW = 708f;
    private const float BaseH = 496f;

    private static readonly string[,] Plates =
    {
        {"ImperialForgeItem","Lasgun","Chainsword"},
        {"CeramiteBar","AstartesHelmet","PlasmaGun"},
        {"HiveLure","TombKey","WarpBeacon"},
        {"DreadnoughtCore","KnightCore","OrbitalTargeter"},
        {"RoyalCrown","BroodFang","ShiftingEye"},
        {"BloodSigil","PlagueCenser","SirenPearl"},
        {"TerminatorHelmet","StormLance","VictoryStandard"}
    };
    private static readonly string[] Signals = ["HiveLure","TombKey","WarpBeacon","RoyalCrown","BroodFang",
        "ShiftingEye","BloodSigil","PlagueCenser","SirenPearl"];
    private static readonly Order[] Log = [Order.Hive,Order.Dynasty,Order.Rift,Order.Overlord,Order.Tyrant,
        Order.Change,Order.Blood,Order.Plague,Order.Secrets];
    private static readonly int[] Chapters = [2,2,2,4,4,4,5,5,5];
    private static string L(string name,params object[] args)=> name switch
    {
        "Tab8" => PagesText.Get("Manual.Tab8", "三章", "Fronts"),
        "Heading8" => PagesText.Get("Manual.Heading8", "三线战役  /  战术与进度", "Three Fronts  /  Tactics & Progress"),
        "Tip8" => PagesText.Get("Manual.Tip8", "A、C 通关记录随世界保存，军团誓约随角色保存。", "Chapter victories are saved to the world. Oaths stay with your character."),
        _ => Words.Text("Manual."+name,args)
    };
    private static int Id(string item) => ModContent.Find<ModItem>("Warhammer40kMod/"+item).Type;
    private static readonly Color Gold = new(255,206,108);
    private static readonly Color Green = new(136,239,164);
    private int _w,_h;
    private float _scale;
    private int S(float n) => (int)MathF.Round(n*_scale);
    private static bool Cleared(Order order) => order<=Order.Dynasty ?
        Crusade.World.HasWon((Front)order) : Crusade.World.HasWon(order);

    public override void OnInitialize()
    {
        PagesText.GetUiViewport(out float viewW, out float viewH);
        _scale=Math.Clamp(Math.Min((viewW-20f)/BaseW,(viewH-20f)/BaseH),0.62f,1f);
        _w=S(BaseW);
        _h=S(BaseH);
        Create(_w,_h,true);
        Button(S(656),S(10),S(38),S(34),()=>"X",owner.Close,Enemy,.9f*_scale);
        for(int i=0;i<PageCount;i++)
        {
            int tab=i;
            Color tint = tab == ChaptersPageIndex ? Gilded : Slate;
            Button(S(14+76*i),S(54),S(72),S(34),()=>L("Tab"+tab),()=>owner.Page=tab,tint,.79f*_scale,
                ()=>owner.Page==tab);
        }
        Button(S(16),S(444),S(96),S(36),()=>L("Prev"),()=>owner.Page=(owner.Page+PageCount-1)%PageCount,Teal,.79f*_scale);
        Button(S(596),S(444),S(96),S(36),()=>L("Next"),()=>owner.Page=(owner.Page+1)%PageCount,Teal,.79f*_scale);
        Body.OnLeftClick += (_,e) =>
        {
            if (owner.Page!=7 || e!=Body) return;
            var point=Main.MouseScreen-Body.GetDimensions().ToRectangle().TopLeft();
            if (point.Y<S(132)||point.Y>S(414)) return;
            int at=Math.Clamp((int)((point.X-S(16))/S(228)),0,2)+3*Math.Clamp((int)((point.Y-S(132))/S(96)),0,2);
            owner.Page=Chapters[at];
        };
    }

    private void Icon(SpriteBatch b,int id,Vector2 at,float bound=44)
    {
        Main.instance.LoadItem(id);
        Texture2D tex=TextureAssets.Item[id].Value;
        var src = Main.itemAnimations[id]?.GetFrame(tex) ?? tex.Frame();
        float size=Math.Min(1.25f,bound/Math.Max(src.Width,src.Height))*_scale;
        b.Draw(tex,at.Floor(),src,Color.White,0,src.Size()*.5f,size,SpriteEffects.None,0);
    }

    protected override void Paint(SpriteBatch b,Rectangle area)
    {
        int page=Math.Clamp(owner.Page,0,PageCount-1);
        var w=Crusade.World;
        int won=BitOperations.PopCount((uint)w.Defended)+BitOperations.PopCount((uint)w.Defeated);
        Vector2 Pt(float x,float y) => area.TopLeft()+new Vector2(S(x),S(y));
        Rectangle Box(int x,int y,int width,int height) => new(area.X+S(x),area.Y+S(y),S(width),S(height));
        void Center(string label,float x,float y,Color color,int width,float size=.83f)
            => PanelInk.Text(b,label,Pt(x,y),color,S(width),size*_scale);
        void Line(string label,int x,int y,Color c,int width,float size)
        {
            float fit=Math.Min(size*_scale,S(width)/Math.Max(1,FontAssets.MouseText.Value.MeasureString(label).X));
            Utils.DrawBorderString(b,label,Pt(x,y)+Vector2.UnitY*(6*fit),c,fit,0,.5f);
        }
        Icon(b,Id("FieldManual"),Pt(36,28),34);
        Line(L("Title"),66,27,Gold,350,1.12f);
        Center(L("Progress",won),534,22,w.Complete?Green:Color.White,180,.8f);
        PanelInk.Bar(b,Box(450,36,168,7),won/9f,w.Complete?Green:Gold);
        Center(L("Heading"+page),354,108,Color.LightSkyBlue,660,.94f);
        if (page<7)
        {
            for(int i=0;i<3;i++)
            {
                int idx=3*page+i;
                int y=132+i*96;
                int id=Id(Plates[page,i]);
                Rectangle row=Box(16,y,676,90);
                PanelInk.Fill(b,row,new Color(20,29,48,243));
                bool passed = page is 2 or 4 or 5 && Cleared(Log[Array.IndexOf(Signals,Plates[page,i])]);
                Color accent=passed?Green:Gold;
                PanelInk.Fill(b,Box(16,y,3,90),accent*.75f);
                Icon(b,id,Pt(56,y+45));
                string title=Lang.GetItemNameValue(id);
                Line(title,96,y+17,accent,440,.92f);
                if (passed) Center(L("Won"),628,y+17,Green,106,.76f);
                Line(L("A"+idx),96,y+44,Color.White,580,.81f);
                Line(L("B"+idx),96,y+70,Color.LightSteelBlue,580,.80f);
            }
        }
        else if (page==7)
        {
            for(int i=0;i<Log.Length;i++)
            {
                int x=16+i%3*228, y=132+i/3*96;
                bool wonFight=Cleared(Log[i]);
                var r=Box(x,y,220,90);
                Color face=wonFight ? new Color(22,70,62):new Color(23,32,51);
                PanelInk.Fill(b,r,r.Contains(Main.MouseScreen.ToPoint())?Color.Lerp(face,Color.White,.13f):face);
                Icon(b,Id(Signals[i]),Pt(x+32,y+45),40);
                string title=i<3 ? Words.Text("HUD."+Log[i]):
                    Words.Text("NPCs."+Crusade.Champions[(int)Log[i]-(int)Order.Blood]+".DisplayName");
                Center(title,x+134,y+30,Color.White,152,.84f);
                Center(L(wonFight?"Won":"Open"),x+134,y+60,wonFight?Green:Gold,152,.78f);
            }
        }
        else
        {
            ManualChapterView.Draw(b, area, _scale);
        }
        bool far = (w.Active || w.DuskArmed) &&
            Main.LocalPlayer.DistanceSQ(w.Active ? w.Beacon : w.DuskSite)>240*240;
        string status = far ?
            Words.Text(w.Active ? "HUD."+w.Theatre : "HUD.Appointment")+"   "+DefenceMap.Bearing(w) :
            w.Active ? Words.Text("HUD."+w.Theatre)+"   "+w.Wave+"/3   "+w.Integrity+"%" :
            w.DuskArmed ? L("Dusk") : w.Cooldown>0 ? L("Rest",(w.Cooldown+59)/60) :
            w.Complete && page!=ChaptersPageIndex ? L("Complete") : L("Tip"+page);
        Center(status,354,462,w.Complete && page!=ChaptersPageIndex?Green:Color.LightCyan,464,.78f);
    }
}
