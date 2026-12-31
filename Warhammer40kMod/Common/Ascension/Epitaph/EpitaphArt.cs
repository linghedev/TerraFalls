using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.NPCs.Bosses;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Client-only world-space scenic renderer, audio/particle cue director, animated collapse
/// visualizer, and unique boss defeat animations for Sonic Temple and Necropolis Tomb.
/// Strictly read-only on EpitaphScene; zero tile edits; dedServ / ReduceFlashes / ShowBattleSky safe.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class EpitaphEffects : ModSystem
{
    private EpitaphScene _prev;
    private ushort _mark;

    internal static bool InRange => !Main.dedServ && !Main.gameMenu && Main.LocalPlayer.active
        && EpitaphSystem.Instance.Active
        && Main.LocalPlayer.DistanceSQ(EpitaphSystem.Instance.Scene.Center) < 2160f * 2160f;

    public override void OnWorldUnload()
    {
        _prev = default;
        _mark = 0;
    }

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (!InRange || !BattleEffects.Options.ShowBattleSky) return;
        var s = EpitaphSystem.Instance.Scene;
        float k = s.Fade * (s.IsTomb ? 0.72f : 0.78f);
        if (s.IsSonic)
        {
            tileColor = Color.Lerp(tileColor, new Color(154, 114, 152), k);
            backgroundColor = Color.Lerp(backgroundColor, new Color(46, 20, 56), k);
        }
        else
        {
            tileColor = Color.Lerp(tileColor, new Color(110, 154, 136), k);
            backgroundColor = Color.Lerp(backgroundColor, new Color(14, 38, 42), k);
        }
    }

    public override void PostUpdateEverything()
    {
        if (!InRange) { _prev = default; return; }
        var sys = EpitaphSystem.Instance;
        var s = sys.Scene;
        if (_mark != s.Mark) { _mark = s.Mark; _prev = default; }

        bool phaseChanged = _prev.Phase != s.Phase;
        bool replay = !phaseChanged && s.Tick <= _prev.Tick && _prev.Stage == s.Stage && _prev.UltState == s.UltState && _prev.UltBeat == s.UltBeat;
        bool Cross(int tick) => s.Tick >= tick && (phaseChanged ? s.Tick - tick < 6 : _prev.Tick < tick);

        Vector2 altar = s.Center - Vector2.UnitY * 56f;

        // Ambient architectural lighting (capped & mild)
        float lightK = s.Fade * (BattleEffects.Reduced ? 0.55f : 0.85f);
        Vector3 rgb = s.IsTomb ? new Vector3(0.22f, 0.72f, 0.30f) : new Vector3(0.82f, 0.32f, 0.64f);
        Lighting.AddLight(s.Left - Vector2.UnitY * 72f, rgb * lightK);
        Lighting.AddLight(s.Right - Vector2.UnitY * 72f, rgb * lightK);
        Lighting.AddLight(altar, rgb * (lightK * 1.1f));

        if (replay) return;

        // 1. Intro cues (5-15s original staged entrance)
        if (s.Phase == EpitaphPhase.Intro)
        {
            if (s.IsSonic)
            {
                if (Cross(20)) BattleEffects.Play("Sonic", altar, 0.55f, -0.35f);
                if (Cross(150)) { BattleEffects.Play("Toll", s.Left, 0.72f, -0.20f); BattleEffects.Burst(s.Left - Vector2.UnitY * 140f, EpitaphSystem.SonicMagenta, 16, 6f); }
                if (Cross(235)) { BattleEffects.Play("Toll", s.Right, 0.72f, 0.05f); BattleEffects.Burst(s.Right - Vector2.UnitY * 140f, EpitaphSystem.SonicMagenta, 16, 6f); }
                if (Cross(315)) BattleEffects.Play("Lock", altar, 0.78f, 0.15f);
                if (Cross(340))
                {
                    BattleEffects.Play("Split", altar, 0.88f, -0.18f);
                    BattleEffects.Kick(altar, 7f, 1500f);
                    EngineEffects.SpawnShockwave(altar - Vector2.UnitY * 90f, 14f, 180f, EpitaphSystem.SonicMagenta, EpitaphSystem.SonicGold, 24, false);
                    EngineEffects.SpawnDebris(altar - Vector2.UnitY * 110f, 18, 4f, 10f, new Color(92, 66, 108), EpitaphSystem.SonicGold, -3.5f);
                }
                if (Cross(515))
                {
                    BattleEffects.Play("Sonic", altar, 0.92f, 0.05f);
                    BattleEffects.Kick(altar, 8f, 1600f);
                    EngineEffects.SpawnShockwave(s.Center, 18f, 240f, EpitaphSystem.SonicMagenta, Color.White, 28, true);
                }
            }
            else
            {
                if (Cross(20)) BattleEffects.Play("Servo", altar, 0.60f, -0.35f);
                if (Cross(160)) { BattleEffects.Play("Gauss", s.Left, 0.68f, -0.25f); BattleEffects.Burst(s.Left - Vector2.UnitY * 120f, EpitaphSystem.TombEmerald, 16, 5.5f); }
                if (Cross(240)) { BattleEffects.Play("Gauss", s.Right, 0.68f, -0.10f); BattleEffects.Burst(s.Right - Vector2.UnitY * 120f, EpitaphSystem.TombEmerald, 16, 5.5f); }
                if (Cross(360))
                {
                    BattleEffects.Play("Rift", altar, 0.85f, -0.25f);
                    BattleEffects.Kick(altar, 7f, 1500f);
                    EngineEffects.SpawnShockwave(s.Center, 16f, 210f, EpitaphSystem.TombEmerald, EpitaphSystem.TombGold, 26, true);
                    EngineEffects.SpawnDebris(altar - Vector2.UnitY * 40f, 18, 4f, 10f, new Color(36, 54, 60), EpitaphSystem.TombEmerald, -5f);
                }
                if (Cross(535))
                {
                    BattleEffects.Play("Toll", altar, 0.92f, -0.22f);
                    BattleEffects.Kick(altar, 8f, 1600f);
                    EngineEffects.SpawnShockwave(altar - Vector2.UnitY * 90f, 20f, 220f, EpitaphSystem.TombEmerald, Color.White, 24, false);
                }
            }
        }

        // 2. Duel start & Stage transitions (Animated Collapse at Stage 2, Escalation at Stage 3)
        if (phaseChanged && s.Phase == EpitaphPhase.Duel)
        {
            BattleEffects.Play(s.IsTomb ? "Toll" : "Sonic", altar, 0.82f, 0.08f);
            BattleEffects.Burst(altar - Vector2.UnitY * 110f, sys.Accent, 26, 9f);
        }

        if (s.Stage >= 2 && _prev.Stage < 2)
        {
            BattleEffects.Play("Strike", altar, 0.94f, -0.24f);
            BattleEffects.Play(s.IsTomb ? "Overload" : "Split", altar, 0.85f, -0.12f);
            BattleEffects.Kick(altar, 10f, 1750f);
            Color rock = s.IsTomb ? new Color(34, 52, 58) : new Color(96, 70, 112);
            EngineEffects.SpawnDebris(s.Left - Vector2.UnitY * 135f, 16, 4f, 11f, rock, sys.Accent, -3.5f);
            EngineEffects.SpawnDebris(s.Right - Vector2.UnitY * 135f, 16, 4f, 11f, rock, sys.Accent, -3.5f);
            EngineEffects.SpawnShockwave(s.Center, 22f, 290f, sys.Accent, Color.LightGoldenrodYellow, 30, true);
            EngineEffects.SpawnScorch(s.Left, 52f, sys.Accent, 260);
            EngineEffects.SpawnScorch(s.Right, 52f, sys.Accent, 260);
        }

        if (s.Stage >= 3 && _prev.Stage < 3)
        {
            BattleEffects.Play(s.IsTomb ? "Rift" : "Warp", altar, 0.88f, 0.14f);
            BattleEffects.Kick(altar, 8f, 1600f);
            EngineEffects.SpawnShockwave(altar - Vector2.UnitY * 100f, 18f, 240f, sys.Accent, Color.White, 26, false);
        }

        // 3. Ultimate counterplay cues
        if (s.IsSonic && s.UltState == EpitaphUltState.Active)
        {
            bool newBeat = _prev.UltState != EpitaphUltState.Active || _prev.UltBeat != s.UltBeat;
            if (newBeat)
                BattleEffects.Play("Lock", s.PadPosition(s.UltPad), 0.65f, -0.12f + s.UltBeat * 0.14f);
            if (s.UltTick >= EpitaphSystem.SonicWindowStart && _prev.UltTick < EpitaphSystem.SonicWindowStart)
                BattleEffects.Play("Ready", s.PadPosition(s.UltPad), 0.58f, 0.10f + s.UltBeat * 0.12f);
            if (s.UltHits > _prev.UltHits)
            {
                Vector2 pad = s.PadPosition(s.UltPad) - Vector2.UnitY * 36f;
                BattleEffects.Play("Shield", pad, 0.72f, 0.25f);
                EngineEffects.SpawnShockwave(pad, 10f, 112f, new Color(112, 244, 255), EpitaphSystem.SonicGold, 18, false);
            }
        }
        else if (s.IsTomb && s.UltState == EpitaphUltState.Active && _prev.UltState != EpitaphUltState.Active)
        {
            BattleEffects.Play("Rift", altar, 0.76f, 0.12f);
            BattleEffects.Burst(s.Left - Vector2.UnitY * 96f, EpitaphSystem.TombEmerald, 16, 6f);
            if (s.UltBeatMax >= 2)
                BattleEffects.Burst(s.Right - Vector2.UnitY * 96f, EpitaphSystem.TombEmerald, 16, 6f);
        }

        if (s.UltState == EpitaphUltState.Detonate && _prev.UltState != EpitaphUltState.Detonate)
        {
            BattleEffects.Play(s.IsTomb ? "Gauss" : "Sonic", altar, 0.86f, -0.22f);
            BattleEffects.Kick(altar, 7f, 1500f);
        }

        if (s.BreachTick > 0 && _prev.BreachTick == 0)
        {
            Vector2 at = sys.Boss?.Center ?? altar;
            BattleEffects.Play("Shield", at, 0.90f, 0.24f);
            BattleEffects.Kick(at, 7f, 1500f);
            BattleEffects.Burst(at, Color.LightGoldenrodYellow, 32, 9.5f);
            EngineEffects.SpawnShockwave(at, 14f, 175f, Color.LightGoldenrodYellow, sys.Accent, 24, false);
        }

        // 4. Unique Defeat Animation & Restoration cues
        if (phaseChanged && s.Phase == EpitaphPhase.Victory)
        {
            BattleEffects.Play(s.IsTomb ? "Overload" : "Split", s.DefeatPos, 0.90f, -0.15f);
            BattleEffects.Kick(s.DefeatPos, 9f, 1650f);
            EngineEffects.SpawnShockwave(s.DefeatPos, 16f, 220f, sys.Accent, Color.LightGoldenrodYellow, 30, false);
        }
        if (s.Phase == EpitaphPhase.Victory && Cross(95))
            BattleEffects.Play("Honours", s.Center, 0.76f);
        if (phaseChanged && s.Phase == EpitaphPhase.Lost)
            BattleEffects.Play("Defeat", s.Center, 0.72f);

        _prev = s;
    }

    public override void PostDrawTiles()
    {
        if (!InRange) return;
        var s = EpitaphSystem.Instance.Scene;
        var b = Main.spriteBatch;

        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            if (s.IsSonic) DrawSonicTempleField(b, in s);
            else DrawTombField(b, in s);

            if (s.Phase == EpitaphPhase.Victory)
                DrawUniqueDefeat(b, in s);
        }
        finally
        {
            b.End();
        }
    }

    // =========================================================================
    // Sonic Temple World-Space Architecture, Animated Collapse & Rhythm Pads
    // =========================================================================

    private static void DrawSonicTempleField(SpriteBatch b, in EpitaphScene s)
    {
        float k = s.Fade;
        float introBuild = s.Phase == EpitaphPhase.Intro ? Math.Clamp(s.Tick / 145f, 0f, 1f) : 1f;
        float collapse = s.Stage >= 2 ? Math.Clamp(s.CollapseTick / (float)EpitaphScene.CollapseDuration, 0f, 1f) : 0f;
        float restore = s.Phase == EpitaphPhase.Victory ? Math.Clamp((s.Tick - 60f) / 140f, 0f, 1f) : 0f;
        float ruin = collapse * (1f - restore);
        float a = k * introBuild;
        if (a <= 0.02f) return;

        Color ink = new(16, 10, 24);
        Color marbleDark = new(48, 34, 62);
        Color marbleMid = new(82, 60, 102);
        Color marbleHi = new(126, 98, 146);
        Color brassDark = new(124, 78, 40);
        Color brassHi = new(238, 198, 118);
        Color mag = EpitaphSystem.SonicMagenta;

        // 1. Central Sunken Marble Dais & Rose Archway behind Center
        Vector2 c = ArsenalFx.Snap2(s.Center);
        float daisW = 196f;
        RectWorld(b, c.X - daisW * 0.5f - 2f, c.Y - 14f, daisW + 4f, 16f, ink * (0.88f * a));
        RectWorld(b, c.X - daisW * 0.5f, c.Y - 12f, daisW, 12f, marbleDark * (0.86f * a));
        RectWorld(b, c.X - daisW * 0.46f, c.Y - 12f, daisW * 0.92f, 4f, marbleHi * (0.78f * a));

        // Central gothic arch pillars (split at keystone during Intro tick 340+ and Stage 3)
        float archCrack = (s.Phase == EpitaphPhase.Intro ? Math.Clamp((s.Tick - 340f) / 40f, 0f, 1f) : 1f)
            * (s.Stage >= 3 ? 1.55f : 0.65f) * (1f - restore);
        for (int side = -1; side <= 1; side += 2)
        {
            float px = c.X + side * (66f + archCrack * 10f);
            float ph = 156f * introBuild;
            RectWorld(b, px - 10f, c.Y - ph, 20f, ph, ink * (0.80f * a));
            RectWorld(b, px - 8f, c.Y - ph + 2f, 16f, ph - 4f, marbleDark * (0.76f * a));
            RectWorld(b, px + (side < 0 ? -6f : 2f), c.Y - ph + 4f, 4f, ph - 8f, marbleMid * (0.76f * a));
            // Brass organ reed pipes nestled beside the central arch
            for (int r = 0; r < 3; r++)
            {
                float rx = px + side * (12f + r * 6f);
                float rh = (92f - r * 18f) * introBuild;
                RectWorld(b, rx - 2f, c.Y - rh, 4f, rh, brassDark * (0.75f * a));
                RectWorld(b, rx - 2f, c.Y - rh, 2f, rh * 0.7f, brassHi * (0.68f * a));
            }
        }

        // Diegetic 3-beat harmonic equalizer bars embedded in the central dais
        for (int i = 0; i < 3; i++)
        {
            float bx = c.X + (i - 1) * 34f;
            bool hit = (s.UltHitMask & (1 << i)) != 0;
            bool cur = s.UltState == EpitaphUltState.Active && s.UltBeat == i;
            Color barCol = hit ? new Color(112, 244, 255) : cur ? brassHi : mag * 0.55f;
            float bh = hit ? 24f : cur ? 16f + 6f * MathF.Sin(s.Age * 0.35f) : 10f;
            RectWorld(b, bx - 8f, c.Y - 12f - bh, 16f, bh, ink * (0.90f * a));
            RectWorld(b, bx - 6f, c.Y - 10f - bh, 12f, bh - 2f, barCol * (0.92f * a));
        }

        // 2. Twin Fluted Acoustic Columns at Left and Right (with Stage 2 Animated Collapse!)
        DrawSonicColumn(b, s.Left, -1, introBuild, ruin, s.CollapseTick, a, ink, marbleDark, marbleMid, marbleHi, brassHi, mag);
        DrawSonicColumn(b, s.Right, 1, introBuild, ruin, s.CollapseTick, a, ink, marbleDark, marbleMid, marbleHi, brassHi, mag);

        // 3. Intro summoning vortex above central altar (ticks 350..570)
        if (s.Phase == EpitaphPhase.Intro && s.Tick >= 340)
        {
            float vFrac = Math.Clamp((s.Tick - 340f) / 210f, 0f, 1f);
            Vector2 apex = c - Vector2.UnitY * 176f;
            BattleEffects.Ring(apex, MathHelper.Lerp(92f, 26f, vFrac), mag * (0.85f * k), 3f, 24, s.Age * 0.08f);
            BattleEffects.Ring(apex, MathHelper.Lerp(54f, 14f, vFrac), brassHi * (0.90f * k), 2f, 16, -s.Age * 0.12f);
        }

        // 4. Harmonic Counter-Pads on the arena floor (crystal clear even with Sky OFF & ReduceFlashes ON)
        if (s.Phase == EpitaphPhase.Duel && s.UltState == EpitaphUltState.Active)
        {
            Vector2 pad = ArsenalFx.Snap2(s.PadPosition(s.UltPad));
            float beatFrac = Math.Clamp(s.UltTick / (float)EpitaphSystem.SonicBeatTicks, 0f, 1f);
            bool inWindow = s.UltTick >= EpitaphSystem.SonicWindowStart;
            Color padCol = inWindow ? new Color(112, 246, 255) : mag;
            Color ringCol = inWindow ? brassHi : new Color(255, 164, 224);

            EngineEffects.GroundBrackets(pad, EpitaphSystem.SonicPadRadius, 28f, padCol * 0.95f, inWindow ? 4f : 2f);
            EngineEffects.GroundEllipse(pad - Vector2.UnitY * 4f, EpitaphSystem.SonicPadRadius, 18f, ringCol * (inWindow ? 0.96f : 0.65f), inWindow ? 4f : 2f, 24);
            float shrinkR = MathHelper.Lerp(EpitaphSystem.SonicPadRadius * 1.55f, EpitaphSystem.SonicPadRadius * 0.55f, beatFrac);
            EngineEffects.GroundEllipse(pad - Vector2.UnitY * 4f, shrinkR, shrinkR * 0.22f, padCol * 0.90f, 3f, 20);
        }

        // 5. Breach Feedback Beams from the 3 floor pads into KeeperOfSecrets
        if (s.Phase == EpitaphPhase.Duel && s.BreachTick > EpitaphScene.BreachDuration - 24 && EpitaphSystem.Instance.Boss is { } boss)
        {
            float bf = (s.BreachTick - (EpitaphScene.BreachDuration - 24)) / 24f;
            for (int i = 0; i < 3; i++)
                EngineEffects.PixelBeam(s.PadPosition(i) - Vector2.UnitY * 22f, boss.Center,
                    new Color(112, 244, 255), brassHi, 8f * bf + 2f, bf);
        }
    }

    private static void DrawSonicColumn(
        SpriteBatch b, Vector2 foot, int side, float introBuild, float ruin, int collapseTick, float alpha,
        Color ink, Color marbleDark, Color marbleMid, Color marbleHi, Color brassHi, Color mag)
    {
        Vector2 f = ArsenalFx.Snap2(foot);
        float baseH = 92f * introBuild;
        float topH = 98f * introBuild;

        // Lower intact plinth & fluted shaft
        RectWorld(b, f.X - 24f, f.Y - 14f, 48f, 14f, ink * (0.90f * alpha));
        RectWorld(b, f.X - 20f, f.Y - 12f, 40f, 10f, marbleMid * (0.88f * alpha));
        RectWorld(b, f.X - 18f, f.Y - baseH, 36f, baseH - 12f, ink * (0.88f * alpha));
        RectWorld(b, f.X - 14f, f.Y - baseH + 2f, 28f, baseH - 16f, marbleDark * (0.86f * alpha));
        RectWorld(b, f.X - 8f, f.Y - baseH + 4f, 6f, baseH - 20f, marbleMid * (0.84f * alpha));
        RectWorld(b, f.X + 4f, f.Y - baseH + 4f, 4f, baseH - 20f, marbleHi * (0.76f * alpha));

        // Upper shaft & gilded Choir Bell capital: shears & tumbles sideways during Stage 2 Collapse!
        float fallEase = ruin * ruin;
        float dx = side * fallEase * 56f;
        float dy = fallEase * (baseH - 18f);
        float upperTopY = f.Y - baseH - topH + dy;
        float upperH = MathF.Max(22f, topH * (1f - fallEase * 0.45f));
        float upperW = MathHelper.Lerp(32f, 52f, fallEase);

        RectWorld(b, f.X + dx - upperW * 0.5f - 2f, upperTopY - 2f, upperW + 4f, upperH + 4f, ink * (0.88f * alpha));
        RectWorld(b, f.X + dx - upperW * 0.5f, upperTopY, upperW, upperH, marbleDark * (0.84f * alpha));
        RectWorld(b, f.X + dx - upperW * 0.4f, upperTopY + 2f, upperW * 0.45f, upperH - 4f, marbleMid * (0.82f * alpha));
        // Gilded capital crown & acoustic sigil
        RectWorld(b, f.X + dx - upperW * 0.55f, upperTopY - 6f, upperW * 1.1f, 8f, brassHi * (0.88f * alpha));
        RectWorld(b, f.X + dx - 4f, upperTopY + upperH * 0.35f, 8f, 16f, mag * (0.86f * alpha));

        // Falling masonry chunks during active collapse frames 1..75
        if (collapseTick is > 0 and < 75)
        {
            float t = collapseTick / 75f;
            int chunks = BattleEffects.Reduced ? 3 : 6;
            for (int i = 0; i < chunks; i++)
            {
                float vx = (i - chunks * 0.5f) * 26f + side * 24f;
                float px = f.X + vx * t;
                float py = f.Y - baseH - 40f + t * t * 145f - (i % 3) * 14f;
                if (py > f.Y) continue;
                float cf = (1f - t) * alpha;
                RectWorld(b, px - 6f, py - 6f, 12f, 12f, ink * cf);
                RectWorld(b, px - 4f, py - 4f, 8f, 8f, (i % 2 == 0 ? marbleHi : brassHi) * cf);
            }
        }
    }

    // =========================================================================
    // Necropolis Tomb World-Space Obelisks, Animated Fracture & Gate Tethers
    // =========================================================================

    private static void DrawTombField(SpriteBatch b, in EpitaphScene s)
    {
        float k = s.Fade;
        float introBuild = s.Phase == EpitaphPhase.Intro ? Math.Clamp(s.Tick / 150f, 0f, 1f) : 1f;
        float collapse = s.Stage >= 2 ? Math.Clamp(s.CollapseTick / (float)EpitaphScene.CollapseDuration, 0f, 1f) : 0f;
        float restore = s.Phase == EpitaphPhase.Victory ? Math.Clamp((s.Tick - 60f) / 140f, 0f, 1f) : 0f;
        float fracture = collapse * (1f - restore);
        float a = k * introBuild;
        if (a <= 0.02f) return;

        Color ink = new(8, 12, 16);
        Color basaltDark = new(24, 36, 42);
        Color basaltMid = new(46, 68, 74);
        Color basaltHi = new(88, 118, 112);
        Color gauss = EpitaphSystem.TombEmerald;
        Color gold = EpitaphSystem.TombGold;

        // 1. Central Sarcophagus Gate Plinth & Ground Energy Conduits
        Vector2 c = ArsenalFx.Snap2(s.Center);
        RectWorld(b, c.X - 88f, c.Y - 14f, 176f, 14f, ink * (0.92f * a));
        RectWorld(b, c.X - 84f, c.Y - 12f, 168f, 10f, basaltDark * (0.90f * a));
        RectWorld(b, c.X - 72f, c.Y - 8f, 144f, 4f, gauss * (0.72f * a));

        // Conduit veins running along floor line between Obelisks and Plinth
        BattleEffects.Line(s.Left - Vector2.UnitY * 4f, c - Vector2.UnitY * 4f, gauss * (0.34f * a), 3f);
        BattleEffects.Line(s.Right - Vector2.UnitY * 4f, c - Vector2.UnitY * 4f, gauss * (0.34f * a), 3f);

        // 2. Twin Obsidian Tomb Obelisks (fracture into levitating tethered monolith blocks in Stage 2+!)
        DrawTombObelisk(b, s.Left, -1, introBuild, fracture, s.Age, a, ink, basaltDark, basaltMid, basaltHi, gauss, gold);
        DrawTombObelisk(b, s.Right, 1, introBuild, fracture, s.Age, a, ink, basaltDark, basaltMid, basaltHi, gauss, gold);

        // 3. Intro Phase Gate Pillar tearing open at Center (ticks 355..600)
        if (s.Phase == EpitaphPhase.Intro && s.Tick >= 355)
        {
            float pFrac = Math.Clamp((s.Tick - 355f) / 175f, 0f, 1f);
            float pillarW = MathHelper.Lerp(6f, 54f, MathF.Sin(pFrac * MathHelper.Pi * 0.85f));
            RectWorld(b, c.X - pillarW * 0.5f - 2f, c.Y - 240f, pillarW + 4f, 232f, ink * (0.78f * k));
            RectWorld(b, c.X - pillarW * 0.5f, c.Y - 236f, pillarW, 224f, gauss * (0.55f * k * BattleEffects.Flash));
            RectWorld(b, c.X - pillarW * 0.2f, c.Y - 232f, pillarW * 0.4f, 216f, Color.White * (0.65f * k * BattleEffects.Flash));
        }

        // 4. Breach Feedback Lightning from Obelisks into NecronOverlord
        if (s.Phase == EpitaphPhase.Duel && s.BreachTick > EpitaphScene.BreachDuration - 24 && EpitaphSystem.Instance.Boss is { } boss)
        {
            float bf = (s.BreachTick - (EpitaphScene.BreachDuration - 24)) / 24f;
            int seed = (s.Age / 3) * 37;
            ArsenalFx.JaggedBolt(s.Left - Vector2.UnitY * 120f, boss.Center, gauss, gold, 6f, 16f, seed, 7, bf);
            ArsenalFx.JaggedBolt(s.Right - Vector2.UnitY * 120f, boss.Center, gauss, gold, 6f, 16f, seed + 19, 7, bf);
        }
    }

    private static void DrawTombObelisk(
        SpriteBatch b, Vector2 foot, int side, float introBuild, float fracture, int age, float alpha,
        Color ink, Color basaltDark, Color basaltMid, Color basaltHi, Color gauss, Color gold)
    {
        Vector2 f = ArsenalFx.Snap2(foot);

        // 3 stacked stepped obelisk segments that separate & hover on emerald gravity beams during Stage 2+
        for (int seg = 0; seg < 3; seg++)
        {
            float segW = 46f - seg * 8f;
            float segH = (62f - seg * 6f) * introBuild;
            float baseY = f.Y - seg * 62f * introBuild;
            float hoverLift = fracture * (seg * 22f + MathF.Sin(age * 0.06f + seg * 1.4f + side) * 5f);
            float driftX = fracture * side * seg * 12f;
            float topY = baseY - segH - hoverLift;
            float cx = f.X + driftX;

            // Emerald gravity tether linking separated monolith blocks
            if (seg > 0 && fracture > 0.08f)
            {
                float prevTopY = f.Y - (seg - 1) * 62f * introBuild - (62f - (seg - 1) * 6f) * introBuild - fracture * ((seg - 1) * 22f);
                float prevCx = f.X + fracture * side * (seg - 1) * 12f;
                BattleEffects.Line(new Vector2(prevCx, prevTopY), new Vector2(cx, topY + segH), gauss * (0.85f * fracture * alpha), 4f);
            }

            RectWorld(b, cx - segW * 0.5f - 2f, topY - 2f, segW + 4f, segH + 4f, ink * (0.92f * alpha));
            RectWorld(b, cx - segW * 0.5f, topY, segW, segH, basaltDark * (0.90f * alpha));
            RectWorld(b, cx - segW * 0.5f + 2f, topY + 2f, 6f, segH - 4f, basaltMid * (0.86f * alpha));
            RectWorld(b, cx - segW * 0.5f + 2f, topY + 2f, segW - 4f, 4f, basaltHi * (0.80f * alpha));

            // Glowing emerald necrodermis rune core
            RectWorld(b, cx - 2f, topY + 8f, 4f, MathF.Max(8f, segH - 16f), gauss * (0.88f * alpha));
            if (seg == 2)
                RectWorld(b, cx - 6f, topY + 12f, 12f, 6f, gold * (0.90f * alpha));
        }
    }

    // =========================================================================
    // Unique Bespoke Defeat Animations (Sonic Ribbon Shatter vs Tomb Scanline Recall)
    // =========================================================================

    private static void DrawUniqueDefeat(SpriteBatch b, in EpitaphScene s)
    {
        float t = Math.Clamp(s.Tick / 165f, 0f, 1f);
        if (t >= 1f) return;

        int bossType = s.IsTomb ? ModContent.NPCType<NecronOverlord>() : ModContent.NPCType<KeeperOfSecrets>();
        Texture2D tex = TextureAssets.Npc[bossType].Value;
        if (tex == null || tex.IsDisposed) return;

        int frameH = tex.Height / Math.Max(1, Main.npcFrameCount[bossType]);
        int frameW = tex.Width;
        SpriteEffects fx = s.DefeatFacing > 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Vector2 originPos = s.DefeatPos;
        float flash = BattleEffects.Flash;

        if (s.IsSonic)
        {
            // KeeperOfSecrets Unique Defeat: silhouette freezes, slices into oscillating harmonic
            // horizontal ribbons that dissolve outward into rising golden-magenta acoustic rings!
            const int slices = 14;
            int sliceH = Math.Max(2, frameH / slices);
            float alpha = (1f - t) * (1f - t * 0.35f);

            for (int i = 0; i < slices; i++)
            {
                float frac = i / (float)slices;
                Rectangle src = new(0, frameH * 9 + i * sliceH, frameW, Math.Min(sliceH, frameH - i * sliceH));
                float waveX = MathF.Sin(t * 14f + i * 0.85f) * (t * t * 92f);
                float liftY = -t * t * (45f + frac * 115f);
                Vector2 drawPos = originPos + new Vector2(waveX - frameW * 0.5f, -frameH * 0.5f + i * sliceH + liftY) - Main.screenPosition;
                Color tint = Color.Lerp(EpitaphSystem.SonicMagenta, EpitaphSystem.SonicGold, t * 0.75f) * alpha;
                b.Draw(tex, drawPos, src, tint, 0f, Vector2.Zero, 1f, fx, 0f);
            }

            // 3 expanding concentric choir-collapse rings
            for (int r = 0; r < 3; r++)
            {
                float rt = Math.Clamp(t * 1.35f - r * 0.16f, 0f, 1f);
                if (rt <= 0f || rt >= 1f) continue;
                float rad = 24f + rt * (155f + r * 48f);
                BattleEffects.Ring(originPos, rad, (r == 1 ? EpitaphSystem.SonicGold : EpitaphSystem.SonicMagenta) * ((1f - rt) * flash), 3f, 28);
            }
        }
        else
        {
            // NecronOverlord Unique Defeat: horizontal emerald phase-scanlines deconstruct the
            // necrodermis frame from feet to crown, drawn skyward inside a narrow Tesseract Recall Beam!
            float beamAlpha = MathF.Sin(t * MathHelper.Pi) * flash;
            float beamW = MathHelper.Lerp(38f, 6f, t);
            Vector2 skyTop = originPos - Vector2.UnitY * 560f;
            EngineEffects.PixelBeam(originPos + Vector2.UnitY * 40f, skyTop, EpitaphSystem.TombEmerald, EpitaphSystem.TombGold, beamW, beamAlpha);

            const int slices = 16;
            int sliceH = Math.Max(2, frameH / slices);
            for (int i = 0; i < slices; i++)
            {
                // Bottom slices deconstruct first (frac = 1 -> 0)
                float rowFromBottom = 1f - (i / (float)slices);
                float dissolve = Math.Clamp((t * 1.45f - rowFromBottom * 0.55f) / 0.55f, 0f, 1f);
                if (dissolve >= 1f) continue;

                Rectangle src = new(0, frameH * 9 + i * sliceH, frameW, Math.Min(sliceH, frameH - i * sliceH));
                float ascendY = -dissolve * dissolve * 240f;
                float squeezeX = 1f - dissolve * 0.75f;
                Vector2 centerRow = originPos + new Vector2(0f, -frameH * 0.5f + i * sliceH + ascendY) - Main.screenPosition;
                Color tint = Color.Lerp(Color.White, EpitaphSystem.TombEmerald, Math.Min(1f, dissolve * 1.8f)) * (1f - dissolve);
                b.Draw(tex, centerRow, src, tint, 0f, new Vector2(frameW * 0.5f, 0f), new Vector2(squeezeX, 1f), fx, 0f);
            }
        }
    }

    private static void RectWorld(SpriteBatch b, float worldX, float worldY, float w, float h, Color color)
    {
        if (w <= 0.5f || h <= 0.5f || color.A == 0) return;
        float sw = Math.Max(2f, MathF.Floor((w + 1f) * 0.5f) * 2f);
        float sh = Math.Max(2f, MathF.Floor((h + 1f) * 0.5f) * 2f);
        float sx = MathF.Floor(worldX * 0.5f) * 2f - Main.screenPosition.X;
        float sy = MathF.Floor(worldY * 0.5f) * 2f - Main.screenPosition.Y;
        b.Draw(TextureAssets.MagicPixel.Value, new Vector2(sx, sy),
            new Rectangle(0, 0, 1, 1), color, 0f, Vector2.Zero, new Vector2(sw, sh), SpriteEffects.None, 0f);
    }
}
