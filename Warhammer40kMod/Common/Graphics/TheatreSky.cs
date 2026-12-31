using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.Chapters;

namespace Warhammer40kMod.Common.Graphics;

internal static class FieldArt
{
    private static readonly Dictionary<string,Asset<Texture2D>> Atlas = new();

    internal static void Load()
    {
        foreach (string name in new[] { "DropPod", "ThunderWing", "Relay", "Pylon", "Citadel", "Leviathan",
            "Crescent", "SporeNest", "Wound", "Standard", "Medkit", "Thruster", "Clock" })
            Atlas[name] = ModContent.Request<Texture2D>("Warhammer40kMod/Assets/Field/" + name);
        foreach (string name in new[] { "Dreadnought", "ImperialKnight" })
            Atlas[name] = ModContent.Request<Texture2D>("Warhammer40kMod/Assets/Walkers/" + name);
        Atlas["HeavySaw"] = ModContent.Request<Texture2D>("Warhammer40kMod/Content/Projectiles/HeavySaw");
    }

    internal static Texture2D Get(string key) => Atlas[key].Value;
    internal static void Clear() => Atlas.Clear();
}

public sealed class TheatreScene : ModSceneEffect
{
    internal const string Key = "Warhammer40kMod:Theatre";
    private int _rift, _hive, _dynasty;
    public override SceneEffectPriority Priority => SceneEffectPriority.Event;
    public override int Music => TheatreSky.Current switch
    {
        Front.Hive => _hive, Front.Dynasty => _dynasty, _ => _rift
    };

    public override void Load()
    {
        if (Main.dedServ) return;
        SkyManager.Instance[Key] = new TheatreSky();
        FieldArt.Load();
        _rift = MusicLoader.GetMusicSlot(Mod,"Assets/Music/Vigil");
        _hive = MusicLoader.GetMusicSlot(Mod,"Assets/Music/Chitin");
        _dynasty = MusicLoader.GetMusicSlot(Mod,"Assets/Music/Sepulchre");
    }

    public override void Unload()
    {
        if (!Main.dedServ) BroodArt.ReleaseHull();
        FieldArt.Clear();
        TheatreSky.Clear();
    }

    public override bool IsSceneEffectActive(Player player)
    {
        if (Main.dedServ || player.whoAmI != Main.myPlayer || Main.gameMenu) return false;
        var war = Crusade.World;
        Front field = Front.None;
        TheatreSky.CommanderIndex = -1;
        if (ChapterEffects.InRange)
        {
            var s = ChapterWorld.World.Scene;
            field = s.Story == Chapter.Vigil ? Front.Rift : Front.Hive;
            TheatreSky.CommanderIndex = s.BossIndex;
        }
        else if (war.Theatre != Front.None && player.DistanceSQ(war.Beacon) < 2240*2240) field = war.Theatre;
        else if (TheatreSky.Preview > 0) field = Front.Rift;
        else
        {
            foreach (var n in Main.ActiveNPCs)
            {
                if (!n.boss || n.ModNPC?.Mod != Mod || n.DistanceSQ(player.Center) > 2700*2700) continue;
                TheatreSky.CommanderIndex = n.whoAmI;
                field = n.ModNPC.Name switch
                {
                    "HiveTyrant" => Front.Hive, "NecronOverlord" => Front.Dynasty, _ => Front.Rift
                };
                break;
            }
        }
        TheatreSky.Current = field;
        return field != Front.None;
    }

    public override void SpecialVisuals(Player player, bool isActive)
    {
        // ManageSpecialBiomeVisuals unconditionally touches a scene filter.
        // This is a sky-only effect, so it owns its SkyManager binding directly.
        if (Main.dedServ || player.whoAmI != Main.myPlayer || SkyManager.Instance[Key] is not TheatreSky sky) return;
        bool wanted = isActive && BattleEffects.Options.ShowBattleSky;
        if (wanted == sky.Requested) return;
        if (wanted) SkyManager.Instance.Activate(Key, player.Center);
        else SkyManager.Instance.Deactivate(Key);
    }
}

internal sealed class TheatreSky : CustomSky
{
    private bool _active;
    internal bool Requested => _active;
    private Front _last;
    private float _split;
    internal static Front Current;
    internal static int Preview;
    internal static int CommanderIndex = -1;
    internal static float Intensity;
    private static float Time => (float)(Main.GameUpdateCount % 360000);
    private static int W => Main.screenWidth;
    private static int H => Main.screenHeight;

    internal static void Clear()
    {
        Intensity = 0;
        Current = Front.None;
        CommanderIndex = -1;
        Preview = 0;
    }

    public override void Activate(Vector2 position, params object[] args)
    {
        if (!_active && Preview > 310) _split = 0;
        _active = true;
    }
    public override void Deactivate(params object[] args) => _active = false;
    public override void Reset() { _active = false; Intensity = _split = 0; _last = Front.None; }
    public override bool IsActive() => _active || Intensity > .001f;
    public override float GetCloudAlpha() => 1 - .6f * Intensity;

    public override void Update(GameTime gameTime)
    {
        if (Main.gameMenu) { Reset(); return; }
        if (Current != Front.None && _last != Current)
        {
            _last = Current;
            _split = 0;
        }
        Intensity = MathHelper.Clamp(Intensity + (_active ? .012f : -.009f), 0, 1);
        if (!_active && Intensity <= .001f) { Reset(); return; }
        if (!_active || Main.gamePaused || _last != Front.Rift) return;
        bool divide = Preview is > 0 and < 310 ||
            (Crusade.World.Wave >= 3 && Crusade.World.Theatre == Front.Rift);
        if (divide && _split == 0)
        {
            BattleEffects.Play("Rift",Main.LocalPlayer.Center,.46f,.1f);
            BattleEffects.Kick(Main.LocalPlayer.Center,BattleEffects.Reduced ? 0 : 3);
        }
        _split = MathHelper.Clamp(_split+(divide ? 1f/64 : -1f/45),0,1);
        // Low-intensity reflected light around the player, never a full-screen flash.
        float flare = BattleEffects.Reduced ? 0 : .17f*MathF.Sin(_split*MathHelper.Pi);
        Lighting.AddLight(Main.LocalPlayer.Center - Vector2.UnitY*44,
            new Vector3(.38f+flare,.21f+flare*.45f,.57f+flare)*Intensity);
    }

    public override Color OnTileColor(Color input)
    {
        float amount = .15f * Intensity;
        return Color.Lerp(input, Color.Lerp(input, Crusade.Hue(_last), .47f), amount);
    }

    private static void Segment(SpriteBatch b, Vector2 p, Vector2 q, int width, Color color)
    {
        var d = q-p;
        b.Draw(TextureAssets.MagicPixel.Value,p,new Rectangle(0,0,1,1),color,d.ToRotation(),
            new Vector2(0,.5f), new Vector2(d.Length(),width),SpriteEffects.None,0);
    }

    private static void Ship(SpriteBatch b,string key,Vector2 spot,float size,Color tint,bool flip = false)
    {
        var ship = FieldArt.Get(key);
        b.Draw(ship,spot,null,tint,0,ship.Size()*.5f,size,flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None,0);
    }

    private static float Fraction(float value) => value - MathF.Floor(value);

    private static void Rifts(SpriteBatch b,Vector2 at,float k,float division)
    {
        var texture = FieldArt.Get("Wound");
        float time = Time;
        float pulse = .95f + .048f*MathF.Sin(time*.052f);
        float size = Math.Clamp(W/1050f,.93f,1.9f);
        float split = MathHelper.SmoothStep(0,1,division);
        float strain = Math.Max(0,MathF.Sin(MathHelper.Pi*division));
        Vector2 gap = new Vector2(W*.156f,H*.031f)*split;
        if (!BattleEffects.Reduced && strain > .06f)
        {
            Vector2 start = at-gap;
            for (int j=1; j<=22; j++)
            {
                Vector2 next = at+gap*(j/11f-1f);
                float noise = MathF.Floor(time * .11f);
                float drift = MathF.Sin(j*.54f+noise)+.45f*MathF.Sin(j*1.97f+noise*1.73f);
                float grain = MathF.Sin(j*(noise%13+4.3f)*17.214f);
                next.Y += (drift*10+grain*8)*size*strain;
                next.X += MathF.Sin(j*2.36f+noise)*strain*5*size;
                Segment(b,start,next,7,new Color(131,37,219,0)*(k*.37f*strain));
                Segment(b,start,next,2,new Color(230,198,255)*(k*strain));
                if (j==6 || j==16)
                {
                    Vector2 fork=next;
                    for(int n=1; n<=4; n++)
                    {
                        var tip = fork+new Vector2(grain*8+8*MathF.Cos(noise+n*2.6f),(j==6?1:-1)*(6+4*MathF.Sin(j+noise+n)))*size;
                        Segment(b,fork,tip,2,new Color(188,126,250)*(k*strain*(1-.16f*n)));
                        fork=tip;
                    }
                }
                start = next;
            }
        }
        for (int i=0; i<(division>0 ? 2 : 1); i++)
        {
            float side = i == 0 ? -1 : 1;
            var port = at + gap*side;
            float scale = (1.42f - .36f*split)*size*pulse;
            float reveal = i==0 ? 1 : MathHelper.Clamp(division*4,0,1);
            var extent = new Vector2(scale*(.22f + k*.71f)*(1-.43f*strain),scale);
            var flip = i==0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
            float tilt = .17f*(1-split)-.23f*side*split;
            Color aura = new Color(112,46,174,0)*(k*reveal*.41f*BattleEffects.Flash);
            b.Draw(texture,port,null,aura,tilt,texture.Size()*.5f,extent*1.15f,flip,0);
            b.Draw(texture,port,null,Color.White*(k*reveal),tilt,texture.Size()*.5f,extent,flip,0);
            if(BattleEffects.Reduced) continue;
            float flash = (1 - (time + i*53)%121 / 22)*reveal;
            if (flash <= 0) continue;
            for(int branch=0;branch<4;branch++)
            {
                Vector2 p=port+new Vector2(branch%2==0?-1:1,branch<2?-1:1)*31*size;
                for(int j=0;j<8;j++)
                {
                    float seed=(int)(time/9)*37+branch*113+i*59+j*17;
                    Vector2 d=new((branch%2==0?-1:1)*(18+9*MathF.Sin(seed*3)), (branch<2?-6:10)+MathF.Cos(seed*1.3f)*16);
                    Vector2 to=p+d*size;
                    Segment(b,p,to,6,new Color(140,61,235,0)*(.48f*flash*k));
                    Segment(b,p,to,2,new Color(221,197,255)*(flash*k));
                    p=to;
                }
            }
        }
    }

    private static void Aurora(SpriteBatch b,float k)
    {
        int step = Math.Max(5,W/216);
        for(int x=0;x<W;x+=step)
        {
            float a = (x+Main.screenPosition.X*.06f)/W*9 + Time*.0044f;
            int y = (int)(H*(.13f+.052f*MathF.Sin(a)+.037f*MathF.Cos(2*a)));
            int h = (int)(H*(.12f+.057f*MathF.Sin(3.1f*a)));
            Color glow = Color.Lerp(new Color(18,211,191,0),new Color(126,245,66,0),.5f+.5f*MathF.Cos(a*1.7f));
            for(int j=0;j<4;j++)
            {
                int top=y-h+j*h/4;
                b.Draw(TextureAssets.MagicPixel.Value,new Rectangle(x,top,step,Math.Max(1,h/4+1)),
                    glow*(k*(.035f+j*.053f)));
            }
            b.Draw(TextureAssets.MagicPixel.Value,new Rectangle(x,y,step,3),glow*(k*.32f));
        }
    }

    public override void Draw(SpriteBatch b,float minDepth,float maxDepth)
    {
        if (_last == Front.None || Intensity <= 0 || Main.gameMenu) return;
        bool chapter = ChapterEffects.InRange;
        // Keep the giant iris and the prow in front of the surface mountain
        // layers. They still belong to the sky, behind every tile and NPC.
        float depth = chapter ? .15f : 6.6f;
        if (minDepth > depth || maxDepth <= depth) return;
        if (chapter)
        {
            var s = ChapterWorld.World.Scene;
            if (s.Story == Chapter.Vigil) VigilArt.DrawSky(b, s);
            else BroodArt.DrawSky(b, s);
            return;
        }
        float k = Intensity;
        Color shade = _last switch
        {
            Front.Rift => new Color(44,17,79), Front.Hive => new Color(105,36,65), _ => new Color(8,44,57)
        };
        for (int y=0;y<96;y++)
            b.Draw(TextureAssets.MagicPixel.Value,new Rectangle(0,y*H/144,W,(y+1)*H/144-y*H/144),shade*(k*.69f*(1-y/96f)));

        // Keep the silhouette and its attack windup readable, even at small
        // resolutions. The fleet is in sky space, the boss is in world space.
        Vector2 bossAt = default;
        float margin = 0;
        if ((uint)CommanderIndex < Main.maxNPCs && Main.npc[CommanderIndex] is { active:true, boss:true } boss)
        {
            bossAt = Vector2.Transform(boss.Center - Main.screenPosition,Main.GameViewMatrix.TransformationMatrix);
            margin = Math.Max(boss.width,boss.height)*.65f*Main.GameViewMatrix.Zoom.X;
        }
        float Visibility(Vector2 point,float radius)
        {
            if (margin == 0) return 1;
            float t = MathHelper.Clamp((Vector2.Distance(point,bossAt) - margin - radius) / 115f,0,1);
            return MathHelper.SmoothStep(.12f,.86f,t);
        }
        float scroll = Main.screenPosition.X*.035f;
        Vector2 origin = new(W*.58f + W*.031f*MathF.Sin(scroll*.003f),H*.2f);
        string ship = _last switch { Front.Hive => "Leviathan", Front.Dynasty => "Crescent", _ => "Citadel" };
        Color tint = Color.Lerp(Crusade.Hue(_last),Color.White,.46f);
        if (_last==Front.Dynasty) Aurora(b,k);
        var spot=new Vector2(W*(_last==Front.Rift?.196f:.47f)+MathF.Sin(Time*.003f)*W*(_last==Front.Rift?.049f:.079f),
            H*(_last==Front.Dynasty?.223f:.194f)+7*MathF.Cos(Time*.018f));
        float size=Math.Clamp(W/1110f,.85f,1.85f);
        for (int i=0;i<5;i++)
        {
            float x=Fraction(.15f + i*.216f - (Time*(.038f+i*.006f)+scroll*.7f)/(W+180))*(W+180)-90;
            float y=H*(.10f+i%3*.067f)+MathF.Sin(i*3+Time*.013f)*6;
            float density=MathHelper.Clamp((Vector2.Distance(new Vector2(x,y),spot)/size-104)/65f,0,1);
            if(_last==Front.Rift && Math.Abs(origin.X-x)<W*.21f) density*=.35f;
            var escort = new Vector2(x,y);
            Ship(b,ship,escort,.24f+i*.044f,tint*(density*k*.52f*Visibility(escort,39)));
        }
        if (_last==Front.Rift) Rifts(b,origin,k*Visibility(origin,83*size),_split);
        Ship(b,ship,spot,size,tint*(k*.86f*Visibility(spot,95*size)));

        for(int i=0;i<(BattleEffects.Reduced?28:72);i++)
        {
            float x=Fraction(i*.61803f+(MathF.Sin(Time*.008f+i)*9-scroll)/W);
            float y=Fraction(i*.3313f+Time/(620+i*8));
            float alpha=MathF.Sin(y*MathHelper.Pi)*.54f*k;
            int r=i%4+1;
            b.Draw(TextureAssets.MagicPixel.Value,new Rectangle((int)(W*x),(int)(H*y*.61f),r,r),
                Color.Lerp(Crusade.Hue(_last),Color.White,.28f)*alpha);
        }
    }
}
