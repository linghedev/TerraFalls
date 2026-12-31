using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Chapters;

[Autoload(Side = ModSide.Client)]
public sealed class ChapterEffects : ModSystem
{
    private ChapterScene _prev;
    private ushort _mark;
    private static Vector2 _gun, _hit;
    private static int _fire;

    internal static bool InRange => !Main.dedServ && !Main.gameMenu && Main.LocalPlayer.active &&
        ChapterWorld.World.Active && Main.LocalPlayer.DistanceSQ(ChapterWorld.World.Scene.Center) < 2080 * 2080;

    internal static void Flash(Vector2 from, Vector2 to)
    {
        if (!InRange) return;
        _gun = from;
        _hit = to;
        _fire = 9;
        BattleEffects.Play("Las", from, .42f, -.32f);
        BattleEffects.Sparks(to, DustID.Torch, 7, 3);
    }

    public override void OnWorldUnload()
    {
        _mark = 0; _prev = default; _fire = 0;
    }

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (!InRange || !BattleEffects.Options.ShowBattleSky) return;
        var s = ChapterWorld.World.Scene;
        // Only the light palette changes. The game clock and all other players
        // outside the event keep their actual time of day.
        bool vigil = s.Story == Chapter.Vigil;
        float k = s.Fade * (vigil ? .89f : .62f);
        tileColor = Color.Lerp(tileColor, vigil ? new Color(108, 116, 160) : new Color(168, 125, 158), k);
        backgroundColor = Color.Lerp(backgroundColor, vigil ? new Color(27, 25, 54) : new Color(105, 53, 83), k);
        if(vigil && s.Phase is not (Act.Won or Act.Lost))
        {
            float heat = k * Math.Clamp((s.Age - 434) / 84f, 0, 1);
            backgroundColor = Color.Lerp(backgroundColor, new Color(219, 64, 25), heat);
            tileColor = Color.Lerp(tileColor, new Color(245, 108, 66), heat);
        }
    }

    public override void PostUpdateEverything()
    {
        if (!InRange) { _prev = default; _fire = 0; return; }
        var w = ChapterWorld.World;
        var s = w.Scene;
        if (_mark != w.Mark) { _mark = w.Mark; _prev = default; _fire = 0; }
        bool vigil = s.Story == Chapter.Vigil;
        bool change = _prev.Phase != s.Phase;
        // Network snapshots may pull a predictor backwards. Keep the
        // high-water mark for one-shot cues while rendering the latest state.
        bool replay = !change && s.Tick <= _prev.Tick;
        bool Cross(int tick) => s.Tick >= tick && (change ? s.Tick - tick < 6 : _prev.Tick < tick);
        var here = s.Center - Vector2.UnitY * 30;
        if (_fire > 0) { _fire--; Lighting.AddLight(_gun, 1.05f, .71f, .21f); }
        if (replay) return;
        if (s.Phase == Act.Omen)
        {
            if (vigil)
            {
                if (Cross(114)) BattleEffects.Play("Blink", here, .45f, -.39f);
                if (Cross(319)) BattleEffects.Play("Rift", here, .75f, -.34f);
                if (Cross(355)) BattleEffects.Play("Lock", s.Left, .9f);
                if (Cross(435))
                {
                    BattleEffects.Kick(s.Left, 9, 1650);
                    BattleEffects.Play("Strike", s.Left, .96f, -.29f);
                    var strike = s.Left - Vector2.UnitY * 190;
                    BattleEffects.Sparks(strike, DustID.Smoke, 34, 7, 1.6f);
                    EngineEffects.SpawnShockwave(strike, 8, 149, Color.Orchid, Color.PaleGoldenrod, 25, false);
                    EngineEffects.SpawnDebris(strike, 21, 4, 11, new Color(83,65,86), Color.Gold,-3.2f);
                }
                if (Cross(503)) BattleEffects.Play("Toll", s.Left, .84f, -.42f);
                if (Cross(551)) { BattleEffects.Kick(s.Left, 7, 1450); BattleEffects.Play("Landing", s.Left, .8f, -.4f); }
            }
            else
            {
                if (Cross(80)) BattleEffects.Play("Roar", here, .53f, -.52f);
                if (Cross(260)) BattleEffects.Play("Chitin", here, .65f, -.4f);
                if (Cross(435)) BattleEffects.Play("Servo", s.Left, .75f, -.35f);
                if (Cross(512)) BattleEffects.Play("Servo", s.Right, .75f, -.12f);
            }
        }
        if (change && s.Tick < 12)
        {
            if (s.Phase == Act.Siege) BattleEffects.Play("Alarm", here, .71f);
            if (s.Phase == Act.Descent) BattleEffects.Play(vigil ? "Warp" : "Chitin", here, .81f, -.4f);
            if (s.Phase is Act.Won or Act.Lost)
                BattleEffects.Play(s.Phase == Act.Won ? "Honours" : "Defeat", here, .7f);
        }
        if (s.Phase == Act.Descent && Cross(216))
        {
            BattleEffects.Kick(here, 9, 1640);
            BattleEffects.Play(vigil ? "Split" : "Roar", here, .9f, -.26f);
            BattleEffects.Burst(here, w.Accent, 28, 11);
            EngineEffects.SpawnShockwave(s.Center, 26, 262, w.Accent, Color.LightYellow, 32);
            EngineEffects.SpawnDebris(here, 26, 4, 12, new Color(59,42,61), w.Accent,-7f);
        }
        if (s.EruptionTick > 0 && _prev.EruptionTick == 0)
            BattleEffects.Play("Chitin", s.Eruption, .51f, -.19f);
        if (s.EruptionTick >= 73 && _prev.EruptionTick < 73)
        {
            BattleEffects.Play("Burst", s.Eruption, .71f, -.29f);
            BattleEffects.Kick(s.Eruption, 4, 1180);
            BattleEffects.Sparks(s.Eruption, DustID.Dirt, 23, 7, 1.5f, -Vector2.UnitY * 4, true);
        }
        if (s.GazeTick > 0 && _prev.GazeTick == 0) BattleEffects.Play("Blink", s.Focus, .56f);
        if (s.GazeTick >= 73 && _prev.GazeTick < 73) BattleEffects.Play("Lock", s.Focus, .78f);
        if (s.GazeTick >= 121 && _prev.GazeTick < 121)
        {
            BattleEffects.Kick(s.Focus, 6, 1200);
            BattleEffects.Play("Strike", s.Focus, .83f, .16f);
            BattleEffects.Burst(s.Focus, Color.Violet, 26, 8);
        }
        if (s.Breach > 0 && _prev.Breach == 0 && w.Commander is { } boss)
        {
            BattleEffects.Burst(w.BrokenAt, Color.Cyan, 12, 7);
            BattleEffects.Play("Shield", boss.Center, .89f, .24f);
            BattleEffects.Burst(boss.Center, Color.LightGoldenrodYellow, 38, 10);
        }
        if (vigil && s.Phase == Act.Omen && s.Tick < 350)
            Lighting.AddLight(here, new Vector3(1,.74f,.41f) * Math.Clamp((350-s.Tick)/110f, 0, 1));
        if (!vigil)
        {
            if (s.LeftLife > 0) Lighting.AddLight(s.Left - Vector2.UnitY * 45, .87f, .56f, .22f);
            if (s.RightLife > 0) Lighting.AddLight(s.Right - Vector2.UnitY * 45, .87f, .56f, .22f);
        }
        _prev = s;
    }

    public override void PostDrawTiles()
    {
        if (!InRange) return;
        var s = ChapterWorld.World.Scene;
        var b = Main.spriteBatch;
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            if (s.Story == Chapter.Vigil)
            {
                VigilArt.DrawField(b, s);
                if (s.Phase == Act.Omen)
                {
                    ChapterImpact.Inspection(b, in s);
                    ChapterImpact.Break(s.Left - Vector2.UnitY*190, s.Tick-435, false);
                    ChapterImpact.Break(Vector2.Lerp(s.Left,s.Center,.76f), s.Tick-551, true,.75f);
                }
                Gaze(s);
            }
            else
            {
                BroodArt.DrawField(b, s);
                if (s.Phase == Act.Descent)
                {
                    ChapterImpact.Break(s.Center - Vector2.UnitY*15, s.Tick-214,true,1.35f);
                    for (int d=-1; d<=1; d+=2)
                        ChapterImpact.Break(s.Center + new Vector2(d*92,-16),s.Tick-224,true,.8f);
                }
                if (s.EruptionTick >= 73)
                    ChapterImpact.Break(s.Eruption - Vector2.UnitY*5,s.EruptionTick-73,true,.55f);
                if (s.Phase is Act.Siege or Act.Descent or Act.Duel)
                {
                    Fort(b, s.Left, s.LeftLife);
                    Fort(b, s.Right, s.RightLife);
                }
                if (_fire > 0)
                {
                    BattleEffects.Beam(_gun, _hit, Color.LightGoldenrodYellow, 2 + _fire * .45f, _fire / 9f);
                    BattleEffects.Ring(_gun, 17 - _fire, Color.Orange, 2, 10);
                }
                if (s.EruptionTick is > 0 and < 73)
                {
                    float amount = s.EruptionTick / 72f;
                    BattleEffects.Line(s.Eruption - new Vector2(62, 3), s.Eruption + new Vector2(62, -3), Color.OrangeRed, 3);
                    BattleEffects.Sight(s.Eruption - new Vector2(0, 14), 48 - amount * 32, Color.Gold, amount * 3);
                }
            }
        }
        finally { b.End(); }
    }

    private static void Fort(SpriteBatch b, Vector2 foot, int life)
    {
        if (life == 0) return;
        Vector2 screen = foot - Main.screenPosition;
        bool repair = ChapterWorld.World.Nearby(Main.LocalPlayer) && Main.LocalPlayer.DistanceSQ(foot - Vector2.UnitY * 24) <= 92 * 92 && life < 100;
        Color c = repair ? Color.LightGreen : life < 35 ? Color.OrangeRed : Color.LightGoldenrodYellow;
        PanelInk.Bar(b, new Rectangle((int)screen.X - 38, (int)screen.Y - 76, 76, 7), life / 100f, c);
        if (!repair) return;
        BattleEffects.Line(foot - new Vector2(6, 87), foot + new Vector2(6, -87), c, 4);
        BattleEffects.Line(foot - Vector2.UnitY * 81, foot - Vector2.UnitY * 93, c, 4);
    }

    private static void Gaze(ChapterScene s)
    {
        int tick = s.GazeTick;
        if (tick == 0) return;
        bool locked = tick >= 73;
        Color tint = locked ? new Color(255, 106, 79) : new Color(183, 228, 255);
        Vector2 h = Vector2.UnitY * ChapterWorld.BeamHalfHeight;
        float fade = 1 - Math.Clamp((tick - 129) / 16f, 0, 1);
        BattleEffects.Line(s.Focus - h, s.Focus + h, tint * ((locked ? .23f : .09f) * fade), 60);
        for (int i = -1; i <= 1; i += 2)
        {
            Vector2 p = s.Focus + Vector2.UnitX * i * ChapterWorld.BeamHalfWidth;
            BattleEffects.Line(p - h, p + h, tint * (.75f * fade), locked ? 3 : 2);
        }
        if (tick >= 121)
        {
            float power = Math.Clamp(1 - (tick - 121) / 24f, 0, 1);
            float flash = BattleEffects.Flash;
            BattleEffects.Beam(s.Focus - h, s.Focus + h, Color.Orchid, 56*power+2, power * (.45f+.55f*flash));
            if (s.Breach > 0 && ChapterWorld.World.Commander is { } boss)
            {
                var hit = ChapterWorld.World.BrokenAt;
                ChapterImpact.Break(hit, tick-119,false,.8f);
                var end = Vector2.Lerp(hit,boss.Center,Math.Min(1,(tick-120)/5f));
                EngineEffects.PixelBeam(hit, end, Color.DeepSkyBlue,Color.LightGoldenrodYellow,14*power, power);
            }
        }
        else
        {
            BattleEffects.Sight(s.Focus, 58 - tick * .33f, tint, tick * .025f);
            foreach (var n in Main.ActiveNPCs)
                if (ChapterWorld.World.IsMirror(n))
                {
                    bool aligned = Math.Abs(n.Center.X - s.Focus.X) <= ChapterWorld.BeamHalfWidth + n.width * .5f &&
                        Math.Abs(n.Center.Y - s.Focus.Y) <= ChapterWorld.BeamHalfHeight + n.height * .5f;
                    BattleEffects.Line(n.Center, new(n.Center.X, s.Focus.Y), (aligned ? Color.Gold : Color.Cyan) * .62f, aligned ? 4 : 2);
                    BattleEffects.Sight(n.Center, 39, aligned ? Color.Gold : Color.Cyan, -tick * .025f);
                }
        }
    }
}
