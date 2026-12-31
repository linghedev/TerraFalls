using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Map;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Ascension;

[Autoload(Side = ModSide.Client)]
public sealed class WatchMapLayer : ModMapLayer
{
    public override void Draw(ref MapOverlayDrawContext context, ref string text)
    {
        WatchSystem sys = WatchSystem.Current;
        if (Main.gameMenu || sys == null || !sys.Active || sys.Scene.Ending)
            return;

        Texture2D icon = FieldArt.Get("Clock");
        float scale = (Main.mapFullscreen ? 32f : 22f) / Math.Max(1, icon.Height);
        if (context.Draw(icon, sys.Scene.Anchor / 16f, WatchSystem.WatchAmber,
                new SpriteFrame(1, 1), scale, scale * 1.25f, Alignment.Bottom).IsMouseOver)
        {
            text = Words.Text("Ascension.Watch.Title");
        }
    }
}

/// <summary>
/// Client-only audio, low-effects-safe lighting, 2x2 pixel world-space setpiece &amp; character renderer,
/// and compact tactical Watch HUD with unique outcome storytelling.
/// Never alters world tiles or calls Begin/End on an already-active SpriteBatch.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class WatchClientSystem : ModSystem
{
    private struct TracerFx
    {
        public Vector2 From;
        public Vector2 To;
        public byte Style; // 0 = las amber, 1 = stubber brass, 2 = intercept cyan
        public int Life;
        public int MaxLife;
    }

    private const int MaxTracers = 16;
    private static readonly TracerFx[] Tracers = new TracerFx[MaxTracers];
    private static int _tracerHead;
    private static WatchPhase _lastPhase;
    private static ushort _lastMark;

    internal static bool InVisualRange
    {
        get
        {
            if (Main.dedServ || Main.gameMenu || !Main.LocalPlayer.active) return false;
            WatchSystem sys = WatchSystem.Current;
            return sys != null && sys.Active && Main.LocalPlayer.DistanceSQ(sys.Scene.Anchor) < 2200f * 2200f;
        }
    }

    internal static void ClearClientEffects()
    {
        Array.Clear(Tracers);
        _tracerHead = 0;
        _lastPhase = WatchPhase.Idle;
        _lastMark = 0;
    }

    internal static void AddTracer(Vector2 from, Vector2 to, byte style)
    {
        if (!InVisualRange) return;
        Tracers[_tracerHead] = new TracerFx
        {
            From = from,
            To = to,
            Style = style,
            Life = style == 2 ? 14 : 9,
            MaxLife = style == 2 ? 14 : 9
        };
        _tracerHead = (_tracerHead + 1) % MaxTracers;

        if (style == 2)
        {
            BattleEffects.Burst(to, WatchSystem.WatchCyan, 8, 4.4f);
        }
        else
        {
            BattleEffects.Play(style == 1 ? "Bolt" : "Las", from, 0.36f, style == 1 ? -0.15f : 0.08f, 3);
            BattleEffects.Sparks(to, DustID.Torch, 4, 2.8f);
        }
    }

    internal static void PlayPulse(WatchPulseKind kind, Vector2 at)
    {
        if (!InVisualRange) return;
        switch (kind)
        {
            case WatchPulseKind.Intercept:
                BattleEffects.Play("Split", at, 0.78f, 0.14f, 2);
                BattleEffects.Play("Shield", at, 0.65f, 0.20f, 2);
                BattleEffects.Kick(at, 5f, 1300f);
                BattleEffects.Burst(at, WatchSystem.WatchCyan, 18, 7.2f);
                EngineEffects.SpawnShockwave(at, 14f, 168f, WatchSystem.WatchCyan, Color.LightGoldenrodYellow, 20, grounded: false);
                break;

            case WatchPulseKind.ShelterBlock:
                BattleEffects.Play("Shield", at, 0.82f, 0.10f, 2);
                BattleEffects.Burst(at, WatchSystem.WatchAmber, 16, 6.2f);
                EngineEffects.SpawnShockwave(at, 20f, WatchStage.ShelterRadius, WatchSystem.WatchAmber, Color.White, 22, grounded: false);
                break;

            case WatchPulseKind.ResidentSaved:
                BattleEffects.Play("Ready", at, 0.68f, 0.12f, 2);
                BattleEffects.Burst(at, WatchSystem.WatchAmber, 12, 4.5f);
                break;

            case WatchPulseKind.BarricadeRepair:
                BattleEffects.Play("Servo", at, 0.62f, 0.08f, 2);
                BattleEffects.Sparks(at, DustID.GoldFlame, 10, 3.8f);
                break;

            case WatchPulseKind.RallySignal:
                BattleEffects.Play("Toll", at, 0.56f, 0.16f, 2);
                EngineEffects.SpawnShockwave(at, 12f, 124f, WatchSystem.WatchAmber, WatchSystem.WatchCyan, 16, grounded: false);
                break;

            case WatchPulseKind.BreachStrike:
                BattleEffects.Play("Rift", at, 0.72f, -0.18f, 2);
                BattleEffects.Kick(at, 4.5f, 1400f);
                BattleEffects.Burst(at, WatchSystem.WatchViolet, 14, 5.5f);
                break;

            case WatchPulseKind.BombBlast:
                BattleEffects.Kick(at, 7.5f, 1550f);
                BattleEffects.Burst(at, WatchSystem.WatchViolet, 20, 8f);
                break;
        }
    }

    public override void OnWorldUnload() => ClearClientEffects();

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (!InVisualRange || !BattleEffects.Options.ShowBattleSky) return;
        WatchSnapshot s = WatchSystem.Current.Scene;
        float k = s.Fade * (s.Phase == WatchPhase.Won ? 0.35f : 0.72f);
        Color targetTile = s.Phase == WatchPhase.Won ? new Color(178, 168, 152) : new Color(114, 112, 152);
        Color targetBg = s.Phase == WatchPhase.Won ? new Color(56, 52, 74) : new Color(26, 20, 48);
        tileColor = Color.Lerp(tileColor, targetTile, k);
        backgroundColor = Color.Lerp(backgroundColor, targetBg, k);
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || Main.gameMenu) return;

        for (int i = 0; i < MaxTracers; i++)
            if (Tracers[i].Life > 0) Tracers[i].Life--;

        if (!InVisualRange)
        {
            _lastPhase = WatchPhase.Idle;
            return;
        }

        WatchSnapshot s = WatchSystem.Current.Scene;
        if (_lastMark != s.Mark)
        {
            _lastMark = s.Mark;
            _lastPhase = WatchPhase.Idle;
        }

        if (_lastPhase != s.Phase)
        {
            _lastPhase = s.Phase;
            Vector2 center = s.Anchor - Vector2.UnitY * 32f;
            switch (s.Phase)
            {
                case WatchPhase.EntryStorm:
                    BattleEffects.Play("Alarm", center, 0.65f, -0.10f, 2);
                    break;
                case WatchPhase.StreetClash:
                    BattleEffects.Play("Wave", center, 0.72f, 0f, 2);
                    break;
                case WatchPhase.BombShock:
                    BattleEffects.Play("Lock", center, 0.78f, -0.15f, 2);
                    break;
                case WatchPhase.FinalPush:
                    BattleEffects.Play("Warp", center, 0.76f, -0.22f, 2);
                    break;
                case WatchPhase.Won:
                    BattleEffects.Play("Honours", center, 0.72f, 0f, 2);
                    break;
                case WatchPhase.Lost:
                    BattleEffects.Play("Defeat", center, 0.66f, 0f, 2);
                    break;
            }
        }

        // Low-effects-friendly steady tactical lighting at Sanctuary Vault, Shelter Dome, and Barricades
        float flash = BattleEffects.Flash;
        if (s.Branch == WatchBranch.Rescue)
        {
            Lighting.AddLight(s.Vault - Vector2.UnitY * 38f, 0.85f * flash, 0.62f * flash, 0.24f * flash);
        }
        else
        {
            if (s.LeftBarricade > 0) Lighting.AddLight(s.LeftPost - Vector2.UnitY * 38f, 0.75f * flash, 0.50f * flash, 0.20f * flash);
            if (s.RightBarricade > 0) Lighting.AddLight(s.RightPost - Vector2.UnitY * 38f, 0.75f * flash, 0.50f * flash, 0.20f * flash);
        }
        if (s.ShelterActive)
            Lighting.AddLight(s.ShelterPos - Vector2.UnitY * 32f, 0.92f * flash, 0.76f * flash, 0.34f * flash);
    }

    public override void PostDrawTiles()
    {
        if (!InVisualRange) return;
        WatchSnapshot s = WatchSystem.Current.Scene;
        SpriteBatch b = Main.spriteBatch;

        // PostDrawTiles runs outside Terraria's tile SpriteBatch; safe self-contained Begin/End like ChapterEffects.
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            WatchArt.DrawWorldScene(b, in s);
            DrawTracers();
        }
        finally
        {
            b.End();
        }
    }

    private static void DrawTracers()
    {
        for (int i = 0; i < MaxTracers; i++)
        {
            ref TracerFx t = ref Tracers[i];
            if (t.Life <= 0) continue;
            float alpha = t.Life / (float)Math.Max(1, t.MaxLife);
            Color c = t.Style switch
            {
                2 => WatchSystem.WatchCyan,
                1 => new Color(255, 198, 92),
                _ => new Color(255, 224, 134)
            };
            BattleEffects.Beam(t.From, t.To, c, 2.2f + alpha * 2.6f, alpha);
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int i = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (i >= 0)
            layers.Insert(i, new LegacyGameInterfaceLayer("Warhammer40kMod: Watch HUD", DrawWatchHud, InterfaceScaleType.UI));
    }

    private static bool DrawWatchHud()
    {
        WatchSystem sys = WatchSystem.Current;
        if (sys == null || !sys.Active || Main.gameMenu || Main.hideUI || Main.playerInventory
            || Main.drawingPlayerChat || Main.mapFullscreen || Main.ingameOptionsWindow
            || Main.LocalPlayer.dead || Main.LocalPlayer.ghost
            || ModContent.GetInstance<ManualSystem>()?.Open == true
            || ModContent.GetInstance<DebugPanelSystem>()?.Open == true
            || ModContent.GetInstance<DoctrineUISystem>()?.Open == true)
        {
            return true;
        }

        WatchSnapshot s = sys.Scene;
        Player p = Main.LocalPlayer;
        if (p.DistanceSQ(s.Anchor) > 2500f * 2500f) return true;
        int screenW = Main.screenWidth, screenH = Main.screenHeight;
        if (screenW < 420 || screenH < 300) return true;

        SpriteBatch b = Main.spriteBatch;
        bool outside = !sys.PlayerInArena(p) && !s.Ending;
        bool outcomeCard = s.Ending;

        int width = outcomeCard ? Math.Min(460, screenW - 44) : Math.Clamp(screenW / 3, 276, 360);
        int height = outcomeCard ? 92 : (s.BombActive ? 98 : 84);
        int x = outcomeCard ? (screenW - width) / 2 : 16;
        int y = outcomeCard ? BattleControls.Banner(screenH) : BattleControls.Top(screenH);

        Color accent = outside || s.BombActive
            ? new Color(255, 134, 88)
            : s.Branch == WatchBranch.Rescue ? WatchSystem.WatchAmber : WatchSystem.WatchViolet;

        TacticalChrome.ChamferedFrame(b, new Rectangle(x, y, width, height), accent);

        int left = x + 14;
        int inner = width - 28;

        if (outcomeCard)
        {
            string head = Words.Text("Ascension.Watch.OutcomeTitle." + s.Outcome);
            string body = Words.Text("Ascension.Watch.OutcomeLine." + s.Outcome, s.Rescued, s.Intercepts, s.ShelteredCount);
            string nextHint = s.Phase == WatchPhase.Won
                ? Words.Text(s.TwinReady ? "Ascension.Watch.HudTwinDone" : (s.Branch == WatchBranch.Rescue ? "Ascension.Watch.HudTryHold" : "Ascension.Watch.HudTryRescue"))
                : Words.Text("Ascension.Watch.HudRetry");

            TacticalChrome.FittedText(b, head, new Vector2(x + width * 0.5f, y + 22), TacticalChrome.GoldText, inner, 22, 0.98f, 0.52f, 0.5f);
            TacticalChrome.FittedText(b, body, new Vector2(x + width * 0.5f, y + 48), accent, inner, 17, 0.80f, 0.46f, 0.5f);
            TacticalChrome.FittedText(b, nextHint, new Vector2(x + width * 0.5f, y + 72), TacticalChrome.Parchment, inner, 15, 0.72f, 0.44f, 0.5f);
            return true;
        }

        string title = Words.Text(s.Branch == WatchBranch.Rescue ? "Ascension.Watch.TitleRescue" : "Ascension.Watch.TitleHold");
        TacticalChrome.FittedText(b, title, new Vector2(left, y + 17), TacticalChrome.GoldText, inner - 54, 17, 0.82f);

        int limit = s.Phase switch
        {
            WatchPhase.EntryStorm => WatchSystem.EntryStormTicks,
            WatchPhase.StreetClash => WatchSystem.StreetClashLimit,
            WatchPhase.BombShock => WatchSystem.BombShockLimit,
            _ => WatchSystem.FinalPushLimit
        };
        int secLeft = Math.Max(0, limit - s.Tick + 59) / 60;
        TacticalChrome.FittedText(b, $"{secLeft / 60}:{secLeft % 60:00}", new Vector2(x + width - 14, y + 17),
            secLeft <= 15 ? Color.Salmon : TacticalChrome.Parchment, 50, 16, 0.74f, 0.44f, 1f);

        string objective = outside
            ? Words.Text("Ascension.Watch.HudReturn", p.Center.X < s.Anchor.X ? ">" : "<",
                (int)MathF.Ceiling(p.Distance(s.Anchor) / 16f), Math.Max(0, WatchSystem.WithdrawalLimit - s.Away + 59) / 60)
            : sys.Status(p, (int)s.Branch);
        TacticalChrome.FittedText(b, objective, new Vector2(left, y + 38), accent, inner, 16, 0.76f);

        // Live counters line (Intercepts | Sheltered | Branch counter)
        string counters = s.Branch == WatchBranch.Rescue
            ? Words.Text("Ascension.Watch.HudCountersRescue", s.Rescued, 3, s.Intercepts, s.ShelteredCount)
            : Words.Text("Ascension.Watch.HudCountersHold", s.Kills, s.Quota, s.Intercepts, s.ShelteredCount);
        TacticalChrome.FittedText(b, counters, new Vector2(left, y + 57), TacticalChrome.Parchment, inner, 15, 0.68f);

        // Progress / Integrity bars
        if (s.Branch == WatchBranch.LastStand && s.Phase is WatchPhase.StreetClash or WatchPhase.BombShock or WatchPhase.FinalPush)
        {
            int half = inner / 2 - 4;
            PanelInk.Bar(b, new Rectangle(left, y + 68, half, 7), s.LeftBarricade * 0.01f, s.LeftBarricade < 35 ? Color.Salmon : WatchSystem.WatchAmber);
            PanelInk.Bar(b, new Rectangle(left + half + 8, y + 68, half, 7), s.RightBarricade * 0.01f, s.RightBarricade < 35 ? Color.Salmon : WatchSystem.WatchAmber);
        }
        else
        {
            float progress = s.Phase switch
            {
                WatchPhase.EntryStorm => s.Tick / (float)WatchSystem.EntryStormTicks,
                WatchPhase.StreetClash => s.Rescued / 3f,
                WatchPhase.BombShock => s.BombCycle / (float)Math.Max(1, (int)s.BombTotal),
                _ => 1f
            };
            PanelInk.Bar(b, new Rectangle(left, y + 68, inner, 7), progress, accent);
        }

        // Urgent Bomb Shock countdown strip when armed
        if (s.BombActive)
        {
            float fuseRatio = Math.Clamp(s.BombTimer / (float)Math.Max(1, (int)s.BombMaxTimer), 0f, 1f);
            bool safe = sys.IsPointSheltered(p.Center);
            Color barColor = safe ? TacticalChrome.ReadyMint : new Color(255, 108, 86);
            PanelInk.Bar(b, new Rectangle(left, y + 81, inner, 7), fuseRatio, barColor);
        }

        // Visible unique storytelling caption strip for recent narrative beats (4.5s)
        if (s.Beat != WatchBeat.None && s.BeatAge < 270 && y + height + 32 <= screenH)
        {
            float beatAlpha = s.BeatAge > 230 ? Math.Clamp((270 - s.BeatAge) / 40f, 0f, 1f) : 1f;
            string caption = Words.Text("Ascension.Watch.Beat." + s.Beat, s.Rescued, s.Intercepts, s.ShelteredCount);
            Rectangle strip = new(x, y + height + 4, width, 28);
            TacticalChrome.ChamferedFrame(b, strip, accent, beatAlpha * 0.92f);
            TacticalChrome.FittedText(b, caption, new Vector2(left, strip.Y + 14),
                TacticalChrome.Parchment * beatAlpha, inner, 15, 0.72f, 0.44f);
        }

        return true;
    }
}

/// <summary>
/// Pure 2x2 coarse-pixel Gothic city renderer following terraria-sprite-workflow rules:
/// bold dark silhouettes, 3-value clusters, limited palette + hot amber/violet/cyan accents,
/// zero per-frame allocations, and crisp readability at low effects.
/// </summary>
internal static class WatchArt
{
    private static readonly Color InkDark = new(12, 10, 22);
    private static readonly Color SteelDark = new(34, 40, 56);
    private static readonly Color SteelMid = new(66, 76, 98);
    private static readonly Color SteelLight = new(124, 138, 166);
    private static readonly Color BrassDark = new(118, 76, 26);
    private static readonly Color BrassMid = new(192, 138, 48);
    private static readonly Color BrassLight = new(250, 214, 112);
    private static readonly Color ClothNavy = new(38, 48, 72);
    private static readonly Color ClothRust = new(128, 52, 46);
    private static readonly Color ClothOchre = new(156, 118, 58);
    private static readonly Color ClothTeal = new(44, 96, 108);
    private static readonly Color SkinTone = new(226, 186, 152);
    private static readonly Color WoodDark = new(56, 36, 24);
    private static readonly Color WoodMid = new(96, 64, 40);
    private static readonly Color Sandbag = new(154, 136, 104);
    private static readonly Color WarpDeep = new(74, 24, 134);
    private static readonly Color WarpMid = new(166, 66, 238);
    private static readonly Color WarpHot = new(244, 186, 255);
    private static readonly Color CyanHot = new(112, 234, 255);

    private static float Snap2(float v) => MathF.Floor(v * 0.5f) * 2f;

    private static void RectWorld(SpriteBatch b, float worldX, float worldY, float w, float h, Color c)
    {
        if (w <= 0.5f || h <= 0.5f || c.A == 0 && c.R == 0 && c.G == 0 && c.B == 0) return;
        float sw = Math.Max(2f, Snap2(w + 1f));
        float sh = Math.Max(2f, Snap2(h + 1f));
        Vector2 pos = new(Snap2(worldX) - Main.screenPosition.X, Snap2(worldY) - Main.screenPosition.Y);
        b.Draw(TextureAssets.MagicPixel.Value, pos, new Rectangle(0, 0, 1, 1), c, 0f, Vector2.Zero, new Vector2(sw, sh), SpriteEffects.None, 0f);
    }

    private static void BoxWorld(SpriteBatch b, float cx, float cy, float w, float h, Color c)
        => RectWorld(b, cx - w * 0.5f, cy - h * 0.5f, w, h, c);

    private static void UiRect(SpriteBatch b, Vector2 center, float ox, float oy, float w, float h, float scale, Color c)
    {
        float sw = Math.Max(2f, Snap2(w * scale));
        float sh = Math.Max(2f, Snap2(h * scale));
        Vector2 p = new(Snap2(center.X + ox * scale - sw * 0.5f), Snap2(center.Y + oy * scale - sh * 0.5f));
        b.Draw(TextureAssets.MagicPixel.Value, p, new Rectangle(0, 0, 1, 1), c, 0f, Vector2.Zero, new Vector2(sw, sh), SpriteEffects.None, 0f);
    }

    internal static void DrawWorldScene(SpriteBatch b, in WatchSnapshot s)
    {
        float fade = s.Fade;
        if (fade <= 0.01f) return;

        // 1. Hovering Breach Fissures (strictly non-destructive visual rifts above street flanks)
        if (!s.Ending)
        {
            DrawBreachFissure(b, s.LeftPost + new Vector2(-120f, -110f), s.Age, fade * 0.9f);
            DrawBreachFissure(b, s.RightPost + new Vector2(120f, -110f), s.Age + 41, fade * 0.9f);
        }

        // 2. Branch-specific street setpieces (Sanctuary Vault vs Fortified Street Barricades)
        if (s.Branch == WatchBranch.Rescue)
        {
            DrawSanctuaryVault(b, s.Vault, s.Rescued, s.Age, fade, s.ChapterAKnown);
        }
        else
        {
            DrawBarricade(b, s.LeftPost, -1, s.LeftBarricade, s.Age, fade, s.ChapterAKnown);
            DrawBarricade(b, s.RightPost, 1, s.RightBarricade, s.Age, fade, s.ChapterAKnown);
        }

        // 3. Active Golden Shelter Dome / Aegis Shield Wall (unmistakable even at ReduceFlashes!)
        if (s.ShelterActive)
            DrawShelterZone(b, s.ShelterPos, s.ShelterTimer, s.Age, s.Branch == WatchBranch.Rescue);

        // 4. Specific Guard & Resident Characters with readable 2x2 silhouettes, poses, and overhead cues
        for (int i = 0; i < WatchSnapshot.MaxActors; i++)
        {
            WatchActor actor = s.GetActor(i);
            if (actor.Role == WatchRole.None || actor.State == WatchActorState.Inactive) continue;
            DrawActor(b, in actor, s.Age, fade, s.ChapterAKnown);
        }

        // 5. Bomb landing sightline if bomb is descending or armed
        if (s.BombActive)
            DrawBombGroundTell(b, s.BombTarget, s.BombTimer, s.BombMaxTimer, s.Age);

        // 6. Victory unique storytelling tableau (raised lanterns vs planted standard sky flares)
        if (s.Phase == WatchPhase.Won)
            DrawVictoryTableau(b, in s);
    }

    private static void DrawBreachFissure(SpriteBatch b, Vector2 center, int age, float alpha)
    {
        float pulse = BattleEffects.Reduced ? 0.85f : 0.72f + 0.28f * MathF.Sin(age * 0.11f);
        float h = 58f + MathF.Sin(age * 0.06f) * 6f;
        BoxWorld(b, center.X, center.Y, 18f, h + 10f, InkDark * (0.78f * alpha));
        BoxWorld(b, center.X, center.Y, 12f, h, WarpDeep * (0.85f * alpha));
        BoxWorld(b, center.X, center.Y, 6f, h - 10f, WarpMid * (0.92f * alpha * pulse));
        BoxWorld(b, center.X, center.Y, 2f, h - 22f, WarpHot * (0.95f * alpha * pulse));
    }

    private static void DrawSanctuaryVault(SpriteBatch b, Vector2 feet, byte rescued, int age, float alpha, bool prismGlint)
    {
        // Gothic stone-and-iron Sanctuary Arch & Brazier framing the Vault (pure overlay)
        float cx = feet.X;
        float gy = feet.Y;
        // Pillars
        for (int side = -1; side <= 1; side += 2)
        {
            float px = cx + side * 48f;
            RectWorld(b, px - 8f, gy - 78f, 16f, 78f, InkDark * alpha);
            RectWorld(b, px - 6f, gy - 76f, 12f, 74f, SteelDark * alpha);
            RectWorld(b, px - 4f, gy - 74f, 6f, 70f, SteelMid * alpha);
            RectWorld(b, px - 6f, gy - 82f, 12f, 6f, BrassMid * alpha);
            // Warm sanctuary brazier flame
            float flk = BattleEffects.Reduced ? 1f : 0.82f + 0.18f * MathF.Sin(age * 0.24f + side);
            BoxWorld(b, px, gy - 88f, 10f, 10f, BrassLight * (0.9f * alpha * flk));
            BoxWorld(b, px, gy - 90f, 4f, 6f, Color.White * (0.85f * alpha * flk));
        }

        // Top lintel & sanctuary crest (shows 3 lantern pips filling as residents arrive!)
        RectWorld(b, cx - 54f, gy - 86f, 108f, 10f, InkDark * alpha);
        RectWorld(b, cx - 50f, gy - 84f, 100f, 6f, SteelMid * alpha);
        RectWorld(b, cx - 44f, gy - 84f, 88f, 2f, prismGlint ? CyanHot * (0.7f * alpha) : BrassMid * alpha);

        for (int i = 0; i < 3; i++)
        {
            float lx = cx + (i - 1) * 22f;
            bool lit = i < rescued;
            BoxWorld(b, lx, gy - 94f, 10f, 10f, InkDark * alpha);
            BoxWorld(b, lx, gy - 94f, 6f, 6f, (lit ? BrassLight : SteelDark) * alpha);
        }

        // Readable floor sanctuary bracket
        EngineEffects.GroundBrackets(feet, 54f, 18f, BrassLight * (0.82f * alpha), 2f);
    }

    private static void DrawBarricade(SpriteBatch b, Vector2 feet, int facing, byte hp, int age, float alpha, bool prismGlint)
    {
        float cx = feet.X;
        float gy = feet.Y;
        if (hp == 0)
        {
            // Broken timber rubble overlay (zero real tile damage)
            RectWorld(b, cx - 28f, gy - 10f, 56f, 10f, InkDark * alpha);
            RectWorld(b, cx - 24f, gy - 8f, 48f, 6f, WoodDark * alpha);
            RectWorld(b, cx - 12f, gy - 14f, 16f, 6f, SteelDark * alpha);
            return;
        }

        float height = hp > 50 ? 40f : 30f;
        // Bold ink silhouette
        RectWorld(b, cx - 30f, gy - height - 2f, 60f, height + 2f, InkDark * alpha);
        // Sandbag base tier
        RectWorld(b, cx - 28f, gy - 14f, 56f, 12f, Sandbag * alpha);
        RectWorld(b, cx - 26f, gy - 14f, 52f, 4f, Color.Lerp(Sandbag, Color.White, 0.2f) * alpha);
        // Timber & iron rampart upper tier
        RectWorld(b, cx - 26f, gy - height, 52f, height - 14f, WoodMid * alpha);
        RectWorld(b, cx - 28f, gy - height, 56f, 6f, SteelLight * alpha);
        // Forward steel spikes
        for (int i = -1; i <= 1; i++)
            BoxWorld(b, cx + facing * 28f, gy - 16f - (i + 1) * 8f, 8f, 4f, SteelLight * alpha);

        // Imperial banner pole & cloth
        float poleX = cx - facing * 14f;
        RectWorld(b, poleX - 2f, gy - 72f, 4f, 70f, BrassDark * alpha);
        RectWorld(b, poleX - 2f, gy - 74f, 4f, 4f, BrassLight * alpha);
        float sway = MathF.Sin(age * 0.12f + facing) * 2f;
        RectWorld(b, poleX + (facing > 0 ? -18f : 2f), gy - 68f + sway, 16f, 22f, InkDark * alpha);
        RectWorld(b, poleX + (facing > 0 ? -16f : 4f), gy - 66f + sway, 12f, 18f, ClothRust * alpha);
        BoxWorld(b, poleX + (facing > 0 ? -10f : 10f), gy - 58f + sway, 6f, 6f, (prismGlint ? CyanHot : BrassLight) * alpha);

        // World-space integrity gauge above barricade
        Vector2 screen = feet - Main.screenPosition;
        bool repairable = WatchSystem.Current.PlayerInArena(Main.LocalPlayer)
            && Main.LocalPlayer.Bottom.DistanceSQ(feet) <= 104f * 104f && hp < 100;
        Color barCol = repairable ? TacticalChrome.ReadyMint : hp < 35 ? Color.OrangeRed : BrassLight;
        PanelInk.Bar(b, new Rectangle((int)screen.X - 32, (int)screen.Y - 84, 64, 6), hp * 0.01f, barCol);
    }

    private static void DrawShelterZone(SpriteBatch b, Vector2 feet, short timer, int age, bool isLantern)
    {
        float fade = Math.Clamp(timer / 30f, 0.25f, 1f);
        float pulse = BattleEffects.Reduced ? 0.92f : 0.80f + 0.20f * MathF.Sin(age * 0.16f);
        Color primary = isLantern ? BrassLight : Color.Lerp(BrassLight, CyanHot, 0.35f);
        Vector2 center = feet - Vector2.UnitY * 24f;

        // Crisp high-contrast dome outline + floor brackets (100% readable at ReduceFlashes!)
        BattleEffects.Ring(center, WatchStage.ShelterRadius, InkDark * (0.68f * fade), 6f, 28, MathHelper.Pi, MathHelper.Pi);
        BattleEffects.Ring(center, WatchStage.ShelterRadius, primary * (0.95f * fade * pulse), 3f, 28, MathHelper.Pi, MathHelper.Pi);
        BattleEffects.Ring(center, WatchStage.ShelterRadius - 6f, Color.White * (0.45f * fade), 2f, 24, MathHelper.Pi, MathHelper.Pi);
        EngineEffects.GroundBrackets(feet, WatchStage.ShelterRadius - 6f, 26f, primary * (0.92f * fade), 3f);

        // Subtle overhead "SHELTER" beacon pip
        BoxWorld(b, center.X, center.Y - WatchStage.ShelterRadius - 10f, 12f, 12f, InkDark * fade);
        BoxWorld(b, center.X, center.Y - WatchStage.ShelterRadius - 10f, 6f, 6f, TacticalChrome.ReadyMint * fade);
    }

    private static void DrawBombGroundTell(SpriteBatch b, Vector2 targetFloor, short fuseLeft, short fuseMax, int age)
    {
        float urgency = 1f - Math.Clamp(fuseLeft / (float)Math.Max(1, (int)fuseMax), 0f, 1f);
        Color warn = Color.Lerp(WarpMid, Color.OrangeRed, urgency);
        float pulse = BattleEffects.Reduced ? 0.9f : 0.72f + 0.28f * MathF.Sin(age * (0.18f + urgency * 0.25f));

        // Vertical drop rail + ground blast boundary markers
        BattleEffects.Line(targetFloor - Vector2.UnitY * 320f, targetFloor, warn * (0.45f * pulse), 2f);
        EngineEffects.GroundBrackets(targetFloor, 68f, 20f, warn * 0.95f, 3f);
        BattleEffects.Ring(targetFloor - Vector2.UnitY * 18f, WatchStage.BombBlastRadius, warn * (0.55f * pulse), 2f, 32);
    }

    internal static void DrawShockBomb(SpriteBatch b, NPC npc)
    {
        if (npc.ModNPC is not WatchShockBomb bomb) return;
        float cx = npc.Center.X;
        float cy = npc.Center.Y;
        float fuseRatio = Math.Clamp(bomb.FuseLeft / (float)bomb.FuseMax, 0f, 1f);
        float urgency = 1f - fuseRatio;
        Color hot = Color.Lerp(WarpMid, Color.OrangeRed, urgency);

        // Bold 2x2 pixel Gothic iron-and-amethyst warhead silhouette
        BoxWorld(b, cx, cy, 36f, 44f, InkDark);
        BoxWorld(b, cx, cy, 42f, 32f, InkDark);
        // Dark iron casing + mid highlight
        BoxWorld(b, cx, cy, 32f, 38f, SteelDark);
        BoxWorld(b, cx - 4f, cy - 2f, 14f, 30f, SteelMid);
        // Brass retaining bands
        BoxWorld(b, cx, cy - 12f, 36f, 6f, BrassMid);
        BoxWorld(b, cx, cy + 12f, 36f, 6f, BrassDark);
        // Glowing Warp-Shock core
        BoxWorld(b, cx, cy, 18f, 18f, InkDark);
        BoxWorld(b, cx, cy, 14f, 14f, hot);
        BoxWorld(b, cx, cy, 6f, 6f, WarpHot);

        // Crisp countdown arc & target intercept brackets!
        BattleEffects.Ring(npc.Center, 36f, InkDark * 0.85f, 5f, 24);
        BattleEffects.Ring(npc.Center, 36f, hot, 3f, 24, -MathHelper.PiOver2, MathHelper.TwoPi * fuseRatio);
        BattleEffects.Sight(npc.Center, 46f - urgency * 10f, CyanHot, Main.GameUpdateCount * 0.04f);

        // HP bar so player clearly sees intercept progress
        Vector2 screen = npc.Top - Main.screenPosition;
        PanelInk.Bar(b, new Rectangle((int)screen.X - 24, (int)screen.Y - 18, 48, 6),
            npc.life / (float)Math.Max(1, npc.lifeMax), CyanHot);
    }

    private static void DrawActor(SpriteBatch b, in WatchActor a, int age, float alpha, bool prismGlint)
    {
        if (a.State == WatchActorState.Lost) return;

        float cx = a.Position.X;
        float gy = a.Position.Y;
        int f = a.Facing >= 0 ? 1 : -1;
        bool flashHit = a.HitFlash > 0 && (a.HitFlash % 4) < 2;
        bool moving = a.State is WatchActorState.Following;
        float stride = moving ? MathF.Sin(age * 0.26f) * 3f : 0f;

        if (a.State == WatchActorState.Downed)
        {
            // Prone silhouette with pulsing revive cross so players spot downed residents across floors!
            RectWorld(b, cx - 18f, gy - 12f, 36f, 12f, InkDark * alpha);
            RectWorld(b, cx - 14f, gy - 10f, 28f, 8f, ClothOchre * alpha);
            BoxWorld(b, cx - 10f, gy - 8f, 8f, 8f, SkinTone * alpha);
            float reviveRatio = Math.Clamp(1f - a.DownTimer / 1080f, 0f, 1f);
            BattleEffects.Ring(new Vector2(cx, gy - 14f), 22f, Color.OrangeRed * 0.9f, 2f, 16, -MathHelper.PiOver2, MathHelper.TwoPi * reviveRatio);
            BoxWorld(b, cx, gy - 32f, 10f, 4f, TacticalChrome.ReadyMint);
            BoxWorld(b, cx, gy - 32f, 4f, 10f, TacticalChrome.ReadyMint);
            return;
        }

        // Distinct palette per character role (3-value cluster + one hot accent)
        Color coat = a.Role switch
        {
            WatchRole.LampWarden => ClothNavy,
            WatchRole.Apprentice => ClothOchre,
            WatchRole.HearthKeeper => ClothRust,
            WatchRole.Archivist => ClothTeal,
            WatchRole.WatchSergeant => SteelMid,
            WatchRole.SapperCorporal => ClothOchre,
            WatchRole.HeavyGunner => SteelDark,
            _ => SteelMid
        };
        if (flashHit) coat = Color.White;

        Color trim = a.IsGuard ? BrassMid : (a.IsWarden ? BrassLight : Color.Lerp(coat, Color.White, 0.28f));

        // 1. Bold dark 2px silhouette body
        RectWorld(b, cx - 10f, gy - 42f, 20f, 42f, InkDark * alpha);
        // Legs with crisp walking stride
        RectWorld(b, cx - 6f - stride, gy - 14f, 6f, 14f, SteelDark * alpha);
        RectWorld(b, cx + stride, gy - 14f, 6f, 14f, SteelDark * alpha);
        // Torso & shoulder pauldrons
        RectWorld(b, cx - 8f, gy - 30f, 16f, 18f, coat * alpha);
        RectWorld(b, cx - 8f, gy - 30f, 16f, 4f, trim * alpha);
        // Head / Helmet
        RectWorld(b, cx - 6f, gy - 40f, 12f, 10f, (a.IsGuard ? SteelMid : SkinTone) * alpha);
        if (a.IsGuard || a.IsWarden)
        {
            // Distinct helmet brim / warden hood + visor/crest
            RectWorld(b, cx - 8f, gy - 42f, 16f, 4f, (a.Role == WatchRole.WatchSergeant ? BrassLight : SteelLight) * alpha);
            BoxWorld(b, cx + f * 3f, gy - 35f, 4f, 2f, (prismGlint ? CyanHot : BrassLight) * alpha);
        }

        // 2. Role-specific action gear & readable pose!
        if (a.Role == WatchRole.LampWarden)
        {
            // Raised brass Sanctuary Lantern on pole
            float armY = a.State is WatchActorState.Bracing or WatchActorState.Saluting ? gy - 46f : gy - 34f;
            RectWorld(b, cx + f * 10f - 2f, armY, 4f, 24f, BrassDark * alpha);
            BoxWorld(b, cx + f * 10f, armY - 4f, 12f, 12f, InkDark * alpha);
            BoxWorld(b, cx + f * 10f, armY - 4f, 8f, 8f, BrassLight * alpha);
            BoxWorld(b, cx + f * 10f, armY - 4f, 4f, 4f, Color.White * alpha);
        }
        else if (a.Role == WatchRole.WatchSergeant)
        {
            // Las-carbine / raised chainsword & shoulder bannerette
            bool raised = a.State is WatchActorState.Saluting or WatchActorState.Bracing;
            if (raised)
            {
                RectWorld(b, cx + f * 10f - 2f, gy - 54f, 4f, 28f, SteelLight * alpha);
                RectWorld(b, cx + f * 10f - 2f, gy - 54f, 4f, 6f, BrassLight * alpha);
            }
            else
            {
                RectWorld(b, cx + (f > 0 ? 4f : -22f), gy - 26f, 18f, 6f, InkDark * alpha);
                RectWorld(b, cx + (f > 0 ? 6f : -20f), gy - 24f, 14f, 2f, a.ActionTimer > 0 ? BrassLight : SteelLight);
            }
        }
        else if (a.Role == WatchRole.HeavyGunner)
        {
            // Heavy stubber twin-barrel silhouette
            RectWorld(b, cx + (f > 0 ? 2f : -28f), gy - 26f, 26f, 8f, InkDark * alpha);
            RectWorld(b, cx + (f > 0 ? 4f : -26f), gy - 24f, 22f, 4f, SteelLight * alpha);
            if (a.ActionTimer > 0)
                BoxWorld(b, cx + f * 28f, gy - 22f, 8f, 8f, BrassLight);
        }
        else if (a.Role == WatchRole.SapperCorporal)
        {
            // Wrench / welding arc when repairing barricade
            float swing = a.State == WatchActorState.Repairing ? MathF.Sin(age * 0.45f) * 6f : 0f;
            RectWorld(b, cx + f * 10f - 2f, gy - 28f + swing, 8f, 4f, BrassLight * alpha);
        }
        else if (a.IsResident && a.State == WatchActorState.Pinned)
        {
            // Clear overhead distress chevron so players locate pinned residents across multi-floor rooms!
            float bob = MathF.Sin(age * 0.14f) * 3f;
            BoxWorld(b, cx, gy - 56f + bob, 12f, 12f, InkDark * alpha);
            BoxWorld(b, cx, gy - 56f + bob, 6f, 6f, BrassLight * alpha);
            BattleEffects.Ring(new Vector2(cx, gy - 24f), 26f, BrassLight * 0.65f, 2f, 14);
        }

        // Overhead compact HP bar for exposed residents
        if (a.IsResident && a.State is WatchActorState.Pinned or WatchActorState.Following && a.Hp < a.MaxHp)
        {
            Vector2 sc = new Vector2(cx, gy - 52f) - Main.screenPosition;
            PanelInk.Bar(b, new Rectangle((int)sc.X - 16, (int)sc.Y, 32, 5), a.LifeRatio,
                a.LifeRatio < 0.4f ? Color.OrangeRed : TacticalChrome.ReadyMint);
        }
    }

    private static void DrawVictoryTableau(SpriteBatch b, in WatchSnapshot s)
    {
        float t = Math.Clamp(s.Tick / 90f, 0f, 1f);
        if (s.Branch == WatchBranch.Rescue)
        {
            // Warm hearth lanterns rising gently above the Sanctuary Vault
            for (int i = 0; i < Math.Max(1, (int)s.Rescued); i++)
            {
                float lx = s.Vault.X + (i - 1) * 34f + MathF.Sin(s.Age * 0.05f + i) * 6f;
                float ly = s.Vault.Y - 96f - t * (48f + i * 14f);
                BoxWorld(b, lx, ly, 10f, 12f, InkDark * s.Fade);
                BoxWorld(b, lx, ly, 6f, 8f, BrassLight * s.Fade);
                BoxWorld(b, lx, ly, 2f, 4f, Color.White * s.Fade);
            }
        }
        else
        {
            // Imperial victory flare column over the held Gothic causeway
            Vector2 flare = s.Anchor - new Vector2(0f, 70f + t * 110f);
            BoxWorld(b, flare.X, flare.Y, 12f, 12f, BrassLight * s.Fade);
            BattleEffects.Ring(flare, 18f + t * 28f, BrassLight * (0.75f * s.Fade), 2f, 16);
        }
    }

    // =========================================================================
    // Custom 2x2 Coarse-Pixel Item Icons (Zero external asset dependency)
    // =========================================================================

    internal static void DrawLanternIcon(SpriteBatch b, Vector2 center, Color tint, float scale)
    {
        float s = MathF.Max(0.6f, scale);
        UiRect(b, center, 0f, -10f, 10f, 4f, s, Multiply(tint, BrassMid));
        UiRect(b, center, 0f, 0f, 18f, 22f, s, Multiply(tint, InkDark));
        UiRect(b, center, 0f, -8f, 14f, 4f, s, Multiply(tint, BrassMid));
        UiRect(b, center, 0f, 8f, 14f, 4f, s, Multiply(tint, BrassDark));
        UiRect(b, center, 0f, 0f, 10f, 12f, s, Multiply(tint, BrassLight));
        UiRect(b, center, 0f, -1f, 4f, 6f, s, Multiply(tint, Color.White));
    }

    internal static void DrawSignetIcon(SpriteBatch b, Vector2 center, Color tint, float scale)
    {
        float s = MathF.Max(0.6f, scale);
        UiRect(b, center, 0f, 0f, 22f, 22f, s, Multiply(tint, InkDark));
        UiRect(b, center, 0f, 0f, 18f, 18f, s, Multiply(tint, SteelMid));
        UiRect(b, center, 0f, -6f, 14f, 4f, s, Multiply(tint, BrassLight));
        UiRect(b, center, 0f, 2f, 10f, 10f, s, Multiply(tint, SteelDark));
        UiRect(b, center, 0f, 2f, 4f, 8f, s, Multiply(tint, BrassLight));
        UiRect(b, center, 0f, 0f, 10f, 2f, s, Multiply(tint, BrassMid));
    }

    internal static void DrawHornIcon(SpriteBatch b, Vector2 center, Color tint, float scale)
    {
        float s = MathF.Max(0.6f, scale);
        UiRect(b, center, -5f, 4f, 12f, 8f, s, Multiply(tint, InkDark));
        UiRect(b, center, 3f, -2f, 14f, 14f, s, Multiply(tint, InkDark));
        UiRect(b, center, -5f, 4f, 8f, 4f, s, Multiply(tint, BrassDark));
        UiRect(b, center, 2f, -2f, 10f, 10f, s, Multiply(tint, BrassMid));
        UiRect(b, center, 6f, -4f, 4f, 10f, s, Multiply(tint, BrassLight));
    }

    private static Color Multiply(Color a, Color b) =>
        new((a.R * b.R) / 255, (a.G * b.G) / 255, (a.B * b.B) / 255, (a.A * b.A) / 255);
}
