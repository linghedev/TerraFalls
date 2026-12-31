using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.Graphics.Effects;
using Terraria.ID;
using Terraria.Map;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Scene effect binding ScourgeSky (at depth 0.15f, in front of distant mountains and TheatreSky)
/// and boss music whenever the local player is in range of an active Scourge arena.
/// </summary>
public sealed class ScourgeScene : ModSceneEffect
{
    internal const string SkyKey = "Warhammer40kMod:ScourgeSky";
    private int _bloodMusic, _decayMusic;

    public override SceneEffectPriority Priority => SceneEffectPriority.BossHigh;

    public override int Music => ScourgeSystem.Instance?.State.Arena == ScourgeArena.Decay
        ? _decayMusic
        : _bloodMusic;

    public override void Load()
    {
        if (Main.dedServ) return;
        SkyManager.Instance[SkyKey] = new ScourgeSky();
        _bloodMusic = MusicLoader.GetMusicSlot(Mod, "Assets/Music/LastLight");
        _decayMusic = MusicLoader.GetMusicSlot(Mod, "Assets/Music/Sepulchre");
    }

    public override void Unload()
    {
        if (!Main.dedServ && SkyManager.Instance[SkyKey] is ScourgeSky sky)
            sky.Reset();
    }

    public override bool IsSceneEffectActive(Player player)
    {
        if (Main.dedServ || player.whoAmI != Main.myPlayer || Main.gameMenu) return false;
        return ScourgeEffects.InRange;
    }

    public override void SpecialVisuals(Player player, bool isActive)
    {
        if (Main.dedServ || player.whoAmI != Main.myPlayer || SkyManager.Instance[SkyKey] is not ScourgeSky sky)
            return;
        bool wanted = isActive && BattleEffects.Options.ShowBattleSky;
        if (wanted == sky.Requested) return;
        if (wanted) SkyManager.Instance.Activate(SkyKey, player.Center);
        else SkyManager.Instance.Deactivate(SkyKey);
    }
}

/// <summary>
/// Custom sky layer for Module Scourge. Draws at depth 0.15f behind all world tiles/NPCs/players,
/// rendering the blazing iron-foundry horizon (Blood) or spore-choked belfry mist sky (Decay).
/// </summary>
internal sealed class ScourgeSky : CustomSky
{
    private bool _active;
    private float _intensity;
    internal bool Requested => _active;

    public override void Activate(Vector2 position, params object[] args) => _active = true;
    public override void Deactivate(params object[] args) => _active = false;
    public override void Reset() { _active = false; _intensity = 0f; }
    public override bool IsActive() => _active || _intensity > 0.002f;
    public override float GetCloudAlpha() => 1f - 0.72f * _intensity;

    public override void Update(GameTime gameTime)
    {
        if (Main.gameMenu || !BattleEffects.Options.ShowBattleSky)
        {
            Reset();
            return;
        }
        _intensity = MathHelper.Clamp(_intensity + (_active ? 0.03f : -0.025f), 0f, 1f);
    }

    public override void Draw(SpriteBatch spriteBatch, float minDepth, float maxDepth)
    {
        if (Main.gameMenu || _intensity <= 0.002f || !BattleEffects.Options.ShowBattleSky) return;
        const float depth = 0.15f;
        if (minDepth > depth || maxDepth <= depth) return;

        var sys = ScourgeSystem.Instance;
        if (sys == null || !sys.Active) return;
        ScourgeArt.DrawSky(spriteBatch, sys.State, _intensity);
    }
}

/// <summary>
/// Client-only scenic driver, one-shot audio/VFX cues, lighting palette, and PostDrawTiles world scenery.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class ScourgeEffects : ModSystem
{
    private ScourgeState _prev;
    private ushort _mark;
    private static int _counterBeamTick;
    private static Vector2 _counterBeamFrom;
    private static Vector2 _counterBeamTo;
    private static bool _counterBeamDecay;

    internal static bool InRange => !Main.dedServ && !Main.gameMenu && Main.LocalPlayer.active
        && ScourgeSystem.Instance is { Active: true } sys
        && Main.LocalPlayer.DistanceSQ(sys.State.Center) < 2240f * 2240f;

    public override void OnWorldUnload()
    {
        _prev = default;
        _mark = 0;
        _counterBeamTick = 0;
    }

    internal static void HandleCue(byte cueId, Vector2 pos)
    {
        if (Main.dedServ || !InRange) return;
        var sys = ScourgeSystem.Instance;
        var s = sys.State;

        switch (cueId)
        {
            case ScourgeSystem.CueBridgeCollapse:
                BattleEffects.Kick(pos, 8.5f, 1700f);
                BattleEffects.Play("Strike", pos, 0.92f, -0.25f);
                BattleEffects.Play("Landing", pos, 0.80f, -0.35f);
                EngineEffects.SpawnShockwave(pos - new Vector2(0f, 160f), 20f, 220f, ScourgeSystem.BloodAccent, Color.Gold, 28, false);
                EngineEffects.SpawnDebris(pos - new Vector2(0f, 180f), 26, 4f, 11f, new Color(56, 48, 58), ScourgeSystem.BloodAccent, -4.5f);
                EngineEffects.SpawnSmoke(pos - new Vector2(0f, 150f), 10, 90f, 2.2f, new Color(26, 20, 26), ScourgeSystem.BloodAccent, 12f, 52);
                break;

            case ScourgeSystem.CueTowerSwell:
                BattleEffects.Kick(pos, 7.5f, 1700f);
                BattleEffects.Play("Toll", pos, 0.90f, -0.40f);
                BattleEffects.Play("Spit", pos, 0.78f, -0.30f);
                EngineEffects.SpawnShockwave(s.Left - new Vector2(0f, 140f), 16f, 180f, ScourgeSystem.DecayAccent, Color.LightGoldenrodYellow, 26, false);
                EngineEffects.SpawnShockwave(s.Right - new Vector2(0f, 140f), 16f, 180f, ScourgeSystem.DecayAccent, Color.LightGoldenrodYellow, 26, false);
                EngineEffects.SpawnSmoke(s.Left - new Vector2(0f, 180f), 8, 45f, 2.0f, new Color(34, 46, 26), ScourgeSystem.DecayAccent, 12f, 56);
                EngineEffects.SpawnSmoke(s.Right - new Vector2(0f, 180f), 8, 45f, 2.0f, new Color(34, 46, 26), ScourgeSystem.DecayAccent, 12f, 56);
                break;

            case ScourgeSystem.CueQuenchCounter:
                BattleEffects.Kick(pos, 8f, 1600f);
                BattleEffects.Play("Shield", pos, 0.92f, 0.22f);
                BattleEffects.Play("Overload", pos, 0.80f, 0.15f);
                BattleEffects.Burst(pos, ScourgeSystem.BloodCounter, 28, 9f);
                _counterBeamTick = 42;
                _counterBeamFrom = pos;
                _counterBeamTo = sys.Boss?.Center ?? (s.Center - new Vector2(0f, 200f));
                _counterBeamDecay = false;
                EngineEffects.SpawnShockwave(_counterBeamTo, 18f, 210f, ScourgeSystem.BloodCounter, Color.White, 26, false);
                EngineEffects.SpawnSmoke(_counterBeamTo, 12, 65f, 2.5f, new Color(160, 198, 214), Color.White, 12f, 48);
                break;

            case ScourgeSystem.CuePurgeCounter:
                BattleEffects.Kick(pos, 8.5f, 1600f);
                BattleEffects.Play("Shield", pos, 0.90f, 0.12f);
                BattleEffects.Play("Burst", pos, 0.86f, -0.18f);
                BattleEffects.Burst(pos, ScourgeSystem.DecayCounter, 30, 9.5f);
                _counterBeamTick = 46;
                _counterBeamFrom = pos;
                _counterBeamTo = sys.Boss?.Center ?? (s.Center - new Vector2(0f, 68f));
                _counterBeamDecay = true;
                EngineEffects.SpawnShockwave(pos - new Vector2(0f, 175f), 20f, 220f, ScourgeSystem.DecayCounter, Color.LightYellow, 28, false);
                EngineEffects.SpawnDebris(pos - new Vector2(0f, 180f), 18, 4f, 10f, new Color(66, 74, 42), ScourgeSystem.DecayCounter, -5.5f);
                break;

            case ScourgeSystem.CueUltSlam:
                BattleEffects.Kick(pos, 9.5f, 1750f);
                BattleEffects.Play("Hammer", pos, 0.95f, -0.25f);
                BattleEffects.Play("Burst", pos, 0.85f, -0.30f);
                EngineEffects.SpawnShockwave(s.Center, 24f, 280f, ScourgeSystem.BloodAccent, Color.Gold, 30, true);
                EngineEffects.SpawnScorch(s.Center, 110f, ScourgeSystem.BloodAccent, 240);
                break;

            case ScourgeSystem.CueUltDeluge:
                BattleEffects.Kick(pos, 7.5f, 1650f);
                BattleEffects.Play("Roar", pos, 0.88f, -0.42f);
                BattleEffects.Play("Spit", pos, 0.82f, -0.28f);
                EngineEffects.SpawnShockwave(s.Left, 18f, 200f, ScourgeSystem.DecayAccent, Color.LightGreen, 28, true);
                EngineEffects.SpawnShockwave(s.Right, 18f, 200f, ScourgeSystem.DecayAccent, Color.LightGreen, 28, true);
                break;

            case ScourgeSystem.CueBossDefeat:
                BattleEffects.Kick(pos, 10f, 1850f);
                BattleEffects.Play("Victory", pos, 0.92f, -0.06f);
                BattleEffects.Play("Honours", pos, 0.78f);
                EngineEffects.SpawnShockwave(pos, 26f, 320f, Color.Gold, Color.White, 38, false);
                EngineEffects.SpawnDebris(pos, 32, 4f, 12f,
                    s.Arena == ScourgeArena.Blood ? new Color(64, 34, 34) : new Color(54, 72, 38),
                    Color.Gold, -5.5f);
                break;
        }
    }

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (!InRange || !BattleEffects.Options.ShowBattleSky) return;
        var s = ScourgeSystem.Instance.State;
        bool blood = s.Arena == ScourgeArena.Blood;
        float k = s.Fade * (blood ? 0.68f : 0.64f);
        if (s.Phase == ScourgePhase.Defeat)
        {
            float dawn = Math.Clamp(s.Tick / 180f, 0f, 1f);
            Color warmDawn = new(246, 224, 186);
            tileColor = Color.Lerp(tileColor, warmDawn, k * (0.25f + 0.35f * dawn));
            backgroundColor = Color.Lerp(backgroundColor, warmDawn, k * 0.45f * dawn);
            return;
        }
        Color tileTarget = blood ? new Color(168, 108, 92) : new Color(138, 158, 104);
        Color bgTarget = blood ? new Color(56, 18, 18) : new Color(34, 48, 28);
        tileColor = Color.Lerp(tileColor, tileTarget, k);
        backgroundColor = Color.Lerp(backgroundColor, bgTarget, k);
    }

    public override void PostUpdateEverything()
    {
        if (!InRange)
        {
            _prev = default;
            _counterBeamTick = 0;
            return;
        }

        var sys = ScourgeSystem.Instance;
        var s = sys.State;
        if (_mark != sys.Mark)
        {
            _mark = sys.Mark;
            _prev = default;
            _counterBeamTick = 0;
        }

        if (_counterBeamTick > 0) _counterBeamTick--;

        bool blood = s.Arena == ScourgeArena.Blood;
        bool phaseChanged = _prev.Phase != s.Phase;
        bool replay = !phaseChanged && s.Tick <= _prev.Tick;
        bool Cross(int tick) => s.Tick >= tick && (phaseChanged ? s.Tick - tick < 6 : _prev.Tick < tick);
        Vector2 here = s.Center - Vector2.UnitY * 40f;

        // Ambient world lighting around the set-piece anchors
        if (s.Fade > 0.1f)
        {
            Vector3 rgb = blood ? new Vector3(0.95f, 0.36f, 0.14f) : new Vector3(0.46f, 0.78f, 0.18f);
            Lighting.AddLight(s.Left - new Vector2(0f, 90f), rgb * (0.55f * s.Fade));
            Lighting.AddLight(s.Right - new Vector2(0f, 90f), rgb * (0.55f * s.Fade));
        }

        if (!replay)
        {
            if (s.Phase == ScourgePhase.Intro)
            {
                if (blood)
                {
                    if (Cross(40)) BattleEffects.Play("Servo", s.Left, 0.72f, -0.35f);
                    if (Cross(110)) BattleEffects.Play("Toll", here, 0.78f, -0.30f);
                    if (Cross(180)) BattleEffects.Play("Overload", here, 0.72f, -0.25f);
                    if (Cross(310))
                    {
                        BattleEffects.Play("Strike", s.Left, 0.85f, -0.22f);
                        BattleEffects.Kick(s.Left, 6f, 1550f);
                    }
                    if (Cross(380))
                    {
                        BattleEffects.Play("Landing", s.Left, 0.90f, -0.32f);
                        BattleEffects.Kick(s.Left, 8.5f, 1650f);
                        EngineEffects.SpawnDebris(s.Left - new Vector2(0f, 175f), 22, 3f, 10f, new Color(46, 38, 46), ScourgeSystem.BloodAccent, -3.5f);
                        EngineEffects.SpawnShockwave(s.Left - new Vector2(0f, 175f), 14f, 170f, ScourgeSystem.BloodAccent, Color.Gold, 24, false);
                    }
                    if (Cross(520)) BattleEffects.Play("Roar", here, 0.92f, -0.15f);
                }
                else
                {
                    if (Cross(35)) BattleEffects.Play("Toll", s.Left, 0.80f, -0.45f);
                    if (Cross(130)) BattleEffects.Play("Toll", s.Right, 0.80f, -0.48f);
                    if (Cross(235))
                    {
                        BattleEffects.Play("Spit", s.Left, 0.72f, -0.32f);
                        EngineEffects.SpawnSmoke(s.Left - new Vector2(0f, 170f), 8, 42f, 1.9f, new Color(36, 52, 26), ScourgeSystem.DecayAccent, 12f, 56);
                    }
                    if (Cross(315))
                    {
                        BattleEffects.Play("Spit", s.Right, 0.72f, -0.36f);
                        EngineEffects.SpawnSmoke(s.Right - new Vector2(0f, 170f), 8, 42f, 1.9f, new Color(36, 52, 26), ScourgeSystem.DecayAccent, 12f, 56);
                    }
                    if (Cross(430))
                    {
                        BattleEffects.Play("Burst", here, 0.84f, -0.35f);
                        BattleEffects.Kick(here, 7f, 1550f);
                        EngineEffects.SpawnShockwave(s.Center, 18f, 190f, ScourgeSystem.DecayAccent, Color.LightGoldenrodYellow, 26, true);
                    }
                    if (Cross(545)) BattleEffects.Play("Roar", here, 0.90f, -0.38f);
                }
            }

            if (phaseChanged && s.Tick < 12)
            {
                if (s.Phase == ScourgePhase.Duel)
                    BattleEffects.Play("Alarm", here, 0.72f, blood ? 0.05f : -0.22f);
                else if (s.Phase == ScourgePhase.Withdraw)
                    BattleEffects.Play("Defeat", here, 0.72f);
            }

            // Ultimate telegraph audio alert
            if (s.Phase == ScourgePhase.Duel && s.UltPhase == ScourgeUltPhase.Telegraph && _prev.UltPhase != ScourgeUltPhase.Telegraph)
            {
                BattleEffects.Play("Lock", sys.CounterPosition, 0.86f, 0.10f);
                BattleEffects.Play("Overload", here, 0.72f, blood ? -0.10f : -0.32f);
            }

            // Defeat animated climax secondary bursts
            if (s.Phase == ScourgePhase.Defeat)
            {
                if (Cross(52))
                {
                    BattleEffects.Play("Split", s.DeathPos, 0.82f, 0.08f);
                    BattleEffects.Kick(s.DeathPos, 6f, 1500f);
                }
                if (Cross(112))
                {
                    BattleEffects.Play("Burst", s.DeathPos, 0.92f, -0.12f);
                    BattleEffects.Kick(s.DeathPos, 9f, 1650f);
                    EngineEffects.SpawnShockwave(s.DeathPos, 24f, 290f, Color.Gold, Color.White, 34, false);
                    BattleEffects.Burst(s.DeathPos, Color.Gold, 32, 10f);
                }
            }
        }

        _prev = s;
    }

    public override void PostDrawTiles()
    {
        if (!InRange) return;
        var sys = ScourgeSystem.Instance;
        var s = sys.State;

        var b = Main.spriteBatch;
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            ScourgeArt.DrawFieldScenery(b, sys, in s);

            // Counter jet / backdraft beam burst after player triggers Quench Valve or Purge Brazier
            if (_counterBeamTick > 0)
            {
                float k = _counterBeamTick / (_counterBeamDecay ? 46f : 42f);
                ScourgeArt.DrawCounterDischarge(b, _counterBeamFrom, _counterBeamTo, _counterBeamDecay, k, s.Age);
            }
        }
        finally
        {
            b.End();
        }
    }
}

/// <summary>
/// Map marker while a Scourge set-piece battle is active.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class ScourgeMapLayer : ModMapLayer
{
    public override void Draw(ref MapOverlayDrawContext context, ref string text)
    {
        var sys = ScourgeSystem.Instance;
        if (Main.gameMenu || sys == null || !sys.Active || sys.Ending) return;
        if (!Main.mapFullscreen && Main.LocalPlayer.DistanceSQ(sys.State.Center) < 200f * 200f) return;

        var img = FieldArt.Get(sys.State.Arena == ScourgeArena.Blood ? "Standard" : "SporeNest");
        float scale = (Main.mapFullscreen ? 32f : 22f) / Math.Max(1, img.Height);
        if (context.Draw(img, sys.State.Center / 16f, sys.Accent, new SpriteFrame(1, 1), scale, scale * 1.2f, Alignment.Bottom).IsMouseOver)
        {
            text = Words.Text(sys.State.Arena == ScourgeArena.Blood
                ? "Ascension.Scourge.BloodTitle"
                : "Ascension.Scourge.DecayTitle");
        }
    }
}

/// <summary>
/// Tactical HUD card &amp; dramatic intro/victory title card for Module Scourge.
/// Respects hideUI, inventory, chat, fullscreen map, and other mod panels.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class ScourgeHud : ModSystem
{
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int i = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (i >= 0)
            layers.Insert(i, new LegacyGameInterfaceLayer("Warhammer40kMod: Scourge HUD", Draw, InterfaceScaleType.UI));
    }

    private static bool Draw()
    {
        var sys = ScourgeSystem.Instance;
        if (sys == null || !sys.Active || Main.gameMenu || Main.hideUI || Main.playerInventory || Main.drawingPlayerChat
            || Main.mapFullscreen || Main.ingameOptionsWindow || Main.LocalPlayer.dead || Main.LocalPlayer.ghost
            || ModContent.GetInstance<ManualSystem>()?.Open == true
            || ModContent.GetInstance<DebugPanelSystem>()?.Open == true
            || ModContent.GetInstance<DoctrineUISystem>()?.Open == true)
            return true;

        var s = sys.State;
        var p = Main.LocalPlayer;
        if (p.DistanceSQ(s.Center) > 2500f * 2500f) return true;
        int sw = Main.screenWidth, sh = Main.screenHeight;
        if (sw < 420 || sh < 310) return true;

        bool blood = s.Arena == ScourgeArena.Blood;
        bool outside = !sys.Nearby(p) && !sys.Ending;
        bool ultWarn = s.Phase == ScourgePhase.Duel && s.UltPhase == ScourgeUltPhase.Telegraph;
        bool titleBanner = !outside && (
            (s.Phase == ScourgePhase.Intro && s.Tick >= 60 && s.Tick < sys.IntroDuration - 50)
            || sys.Ending);

        string title = Words.Text(blood ? "Ascension.Scourge.BloodTitle" : "Ascension.Scourge.DecayTitle");
        string subtitle = ResolveSubtitle(sys, s, p, outside);
        Color barCol = outside ? new Color(255, 146, 92)
            : s.Breach > 0 ? TacticalChrome.ReadyMint
            : ultWarn ? sys.CounterColor
            : sys.Accent;

        int width = titleBanner ? Math.Min(432, sw - 48) : Math.Clamp(sw / 4, 248, 336);
        int x = titleBanner ? (sw - width) / 2 : 16;
        int y = titleBanner ? BattleControls.Banner(sh) : BattleControls.Top(sh);
        int h = titleBanner ? 74 : 66;
        var sb = Main.spriteBatch;

        TacticalChrome.ChamferedFrame(sb, new Rectangle(x, y, width, h), barCol);
        int left = x + 14;
        int inner = width - 28;

        if (titleBanner)
        {
            string head = s.Phase == ScourgePhase.Intro
                ? Words.Text(blood ? "Ascension.Scourge.BloodBanner" : "Ascension.Scourge.DecayBanner")
                : title;
            TacticalChrome.FittedText(sb, head, new Vector2(x + width * 0.5f, y + 22),
                TacticalChrome.GoldText, inner, 22, 1.0f, 0.54f, 0.5f);
            TacticalChrome.FittedText(sb, subtitle, new Vector2(x + width * 0.5f, y + 49),
                barCol, inner, 18, 0.84f, 0.48f, 0.5f);
            return true;
        }

        string stageTag = s.Phase == ScourgePhase.Duel
            ? Words.Text("Ascension.Scourge.StageTag", s.Stage)
            : "";
        TacticalChrome.FittedText(sb, title, new Vector2(left, y + 17),
            TacticalChrome.GoldText, inner - (stageTag.Length > 0 ? 74 : 0), 17, 0.84f);
        if (stageTag.Length > 0)
        {
            TacticalChrome.FittedText(sb, stageTag, new Vector2(x + width - 14, y + 17),
                s.Stage >= 3 ? Color.Salmon : TacticalChrome.Parchment, 72, 16, 0.74f, 0.44f, 1f);
        }
        TacticalChrome.FittedText(sb, subtitle, new Vector2(left, y + 38), barCol, inner, 16, 0.78f);

        float prog = s.Phase switch
        {
            ScourgePhase.Intro => Math.Clamp(s.Tick / (float)sys.IntroDuration, 0f, 1f),
            ScourgePhase.Duel when s.Breach > 0 => s.Breach / (float)(blood ? ScourgeSystem.BloodBreachTicks : ScourgeSystem.DecayBreachTicks),
            ScourgePhase.Duel when ultWarn => Math.Clamp(1f - s.UltTick / (float)sys.UltTelegraphDuration, 0f, 1f),
            ScourgePhase.Duel when sys.Boss is { } b => Math.Clamp(b.life / (float)Math.Max(1, b.lifeMax), 0f, 1f),
            _ => 1f
        };
        PanelInk.Bar(sb, new Rectangle(left, y + 51, inner, 6), prog, barCol);
        return true;
    }

    private static string ResolveSubtitle(ScourgeSystem sys, ScourgeState s, Player p, bool outside)
    {
        if (outside)
        {
            string arrow = p.Center.X < s.Center.X ? ">" : "<";
            int tiles = (int)MathF.Ceiling(p.Distance(s.Center) / 16f);
            int secs = Math.Max(0, ScourgeSystem.WithdrawLimit - sys.Away + 59) / 60;
            return Words.Text("Ascension.Scourge.Return", arrow, tiles, secs);
        }

        bool blood = s.Arena == ScourgeArena.Blood;
        return s.Phase switch
        {
            ScourgePhase.Intro => Words.Text(blood ? "Ascension.Scourge.BloodIntroCue" : "Ascension.Scourge.DecayIntroCue"),
            ScourgePhase.Defeat => Words.Text(blood ? "Ascension.Scourge.BloodDefeatHud" : "Ascension.Scourge.DecayDefeatHud"),
            ScourgePhase.Withdraw => Words.Text("Ascension.Scourge.WithdrawHud"),
            ScourgePhase.Duel when s.Breach > 0 => Words.Text("Ascension.Scourge.BreachHud", (s.Breach + 5) / 6 / 10f),
            ScourgePhase.Duel when s.UltPhase == ScourgeUltPhase.Telegraph =>
                Words.Text(blood
                    ? (s.CounterSide < 0 ? "Ascension.Scourge.CounterLeftBlood" : "Ascension.Scourge.CounterRightBlood")
                    : (s.CounterSide < 0 ? "Ascension.Scourge.CounterLeftDecay" : "Ascension.Scourge.CounterRightDecay")),
            ScourgePhase.Duel when s.UltPhase == ScourgeUltPhase.Execute =>
                Words.Text(blood ? "Ascension.Scourge.DodgeSlag" : "Ascension.Scourge.DodgeMiasma"),
            _ => Words.Text(blood ? "Ascension.Scourge.BloodStageCue" + s.Stage : "Ascension.Scourge.DecayStageCue" + s.Stage)
        };
    }
}
