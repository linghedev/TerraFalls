using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.Map;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// World-space 2x2 pixel-art renderer for the Orchard virtual battlefield:
/// creeping roots, split garden arches, twin Sanctum Cleanse Braziers, erupting root spikes,
/// sky-to-ground Devouring Cascade rails (always visible even with ShowBattleSky OFF),
/// and Phase IV Allied Flamethrower + Apothecary Medic reinforcements.
/// Never modifies any tiles or housing.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class OrchardVisuals : ModSystem
{
    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        var sys = OrchardSystem.Instance;
        if (!sys.LocalInRange || !BattleEffects.Options.ShowBattleSky) return;
        float k = sys.Fade * (sys.Phase >= 3 ? 0.72f : 0.48f);
        if (sys.Stage == OrchardStage.Victory)
        {
            tileColor = Color.Lerp(tileColor, new Color(238, 214, 168), k * 0.55f);
            backgroundColor = Color.Lerp(backgroundColor, new Color(128, 96, 58), k * 0.55f);
        }
        else
        {
            tileColor = Color.Lerp(tileColor, new Color(138, 164, 128), k * 0.55f);
            backgroundColor = Color.Lerp(backgroundColor, new Color(36, 56, 48), k * 0.78f);
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.gameMenu) return;
        var sys = OrchardSystem.Instance;
        var localOp = Main.LocalPlayer?.active == true ? Main.LocalPlayer.GetModPlayer<OrchardPlayer>() : null;
        bool drawArena = sys.LocalInRange;
        bool drawRelicRing = localOp != null && localOp.RelicRingVisualTicks > 0;
        if (!drawArena && !drawRelicRing) return;

        SpriteBatch sb = Main.spriteBatch;
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            if (drawArena)
            {
                DrawVirtualGardenFloor(sb, sys);
                if (sys.Stage == OrchardStage.Intro)
                    DrawIntroSeedBulb(sb, sys);
                DrawBrazier(sb, sys.LeftBrazier, sys.LeftBrazierLit, sys.LeftBrazierChoked, sys.Fade, 0);
                DrawBrazier(sb, sys.RightBrazier, sys.RightBrazierLit, sys.RightBrazierChoked, sys.Fade, 1);
                DrawRootSpikes(sb, sys);
                DrawSkyColumns(sb, sys);
                if (sys.Phase >= 4 || (sys.Stage == OrchardStage.Transition && sys.Allies[0].Active))
                    DrawPhase4Allies(sb, sys);
            }

            if (drawRelicRing && Main.LocalPlayer != null)
            {
                float t = 1f - localOp.RelicRingVisualTicks / 28f;
                float r = MathHelper.Lerp(24f, 118f, t);
                float a = (1f - t) * BattleEffects.Flash;
                ArsenalFx.ShockRing(Main.LocalPlayer.Center, r, OrchardPalette.MedicCyan, OrchardPalette.FlameCore, 3f, 22, a);
            }
        }
        finally
        {
            sb.End();
        }
    }

    private static void DrawVirtualGardenFloor(SpriteBatch sb, OrchardSystem sys)
    {
        float k = sys.Fade;
        float sway = Main.GameUpdateCount * 0.045f;

        // Creeping vascular root filaments weaving along the virtual ground line between braziers
        float rootSpread = sys.Stage == OrchardStage.Intro
            ? OrchardPx.SmoothStep(20f, 340f, sys.Tick)
            : 1f;

        if (rootSpread > 0.02f)
        {
            Vector2 lEnd = Vector2.Lerp(sys.Center, sys.LeftBrazier, rootSpread);
            Vector2 rEnd = Vector2.Lerp(sys.Center, sys.RightBrazier, rootSpread);
            OrchardPx.WorldVine(sb, sys.Center + Vector2.UnitY * 4f, lEnd + Vector2.UnitY * 4f,
                -10f, OrchardPalette.BarkDark * k, OrchardPalette.BlightMid * k, 6f, 8, sway);
            OrchardPx.WorldVine(sb, sys.Center + Vector2.UnitY * 4f, rEnd + Vector2.UnitY * 4f,
                -10f, OrchardPalette.BarkDark * k, OrchardPalette.BlightMid * k, 6f, 8, -sway);
        }

        // Phase II+: Virtual splitting conservatory arches flanking the sunken central garden bed!
        if (sys.Phase >= 2 && sys.Stage != OrchardStage.Intro)
        {
            float archFade = k * (sys.Stage == OrchardStage.Victory ? 0.65f : 0.92f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 pillar = (side < 0 ? sys.LeftBrazier : sys.RightBrazier) + new Vector2(side * 155f, 0f);
                // Broken rusted conservatory archway (purely visual background landmark)
                OrchardPx.WorldOutlinedBox(sb, pillar - new Vector2(0f, 68f), 14f, 136f, OrchardPalette.BarkDark * archFade, OrchardPalette.Ink * archFade);
                OrchardPx.WorldBox(sb, pillar - new Vector2(0f, 70f), 6f, 128f, OrchardPalette.BarkMid * archFade);
                // Cracked arched iron rib curving inward
                Vector2 top = pillar - new Vector2(0f, 134f);
                Vector2 bend = top + new Vector2(-side * 72f, -34f);
                Vector2 brokenTip = bend + new Vector2(-side * 46f, 12f);
                OrchardPx.WorldOutlinedLine(sb, top, bend, OrchardPalette.GlassDark * archFade, OrchardPalette.Ink * archFade, 8f);
                OrchardPx.WorldOutlinedLine(sb, bend, brokenTip, OrchardPalette.GlassMid * archFade, OrchardPalette.Ink * archFade, 6f);
                // Glowing cracked glass pane fragment
                OrchardPx.WorldBox(sb, Vector2.Lerp(top, bend, 0.5f) + new Vector2(0f, 10f), 26f, 12f,
                    OrchardPalette.GlassLight * (0.45f * archFade));
            }
        }
    }

    private static void DrawIntroSeedBulb(SpriteBatch sb, OrchardSystem sys)
    {
        float t = sys.Tick;
        if (t < 150f) return;

        float grow = OrchardPx.SmoothStep(150f, 380f, t);
        float rupture = OrchardPx.SmoothStep(360f, OrchardSystem.IntroLength, t);
        Vector2 c = sys.Center - new Vector2(0f, 22f + grow * 36f);
        float pulse = 1f + 0.14f * MathF.Sin(t * 0.22f);
        float w = (28f + grow * 44f) * pulse;
        float h = (34f + grow * 56f) * pulse;

        // Swelling conservatory bulb with glowing cracks
        OrchardPx.WorldOutlinedBox(sb, c, w + 8f, h + 8f, OrchardPalette.BlightDark, OrchardPalette.Ink);
        OrchardPx.WorldBox(sb, c, w, h, OrchardPalette.GlassDark);
        OrchardPx.WorldBox(sb, c, w * 0.52f, h * 0.65f, OrchardPalette.DangerAmber * (0.45f + 0.55f * rupture));
        if (rupture > 0.05f)
        {
            ArsenalFx.ShockRing(c, 42f + rupture * 110f, OrchardPalette.BlightBright, OrchardPalette.DangerAmber, 3f, 20, 1f - rupture * 0.6f);
        }
    }

    private static void DrawBrazier(SpriteBatch sb, Vector2 ground, bool lit, bool choked, float fade, int seed)
    {
        float k = fade;
        Vector2 bowl = ground - new Vector2(0f, 38f);
        float flicker = MathF.Sin(Main.GameUpdateCount * 0.21f + seed * 2.4f);

        // Cleanse refuge boundary ring on ground (immediately communicates safe zone!)
        if (lit)
        {
            Color ringCol = OrchardPalette.MedicCyan * (0.52f * k);
            EngineEffects.GroundEllipse(ground - Vector2.UnitY * 4f, OrchardSystem.BrazierCleanseRadius, 18f, ringCol, 2f, 24);
            BattleEffects.Ring(bowl, 24f + flicker * 2f, OrchardPalette.FlameMid * (0.55f * k), 2f, 14);
        }

        // Iron tripod stand + bowl
        OrchardPx.WorldOutlinedLine(sb, ground + new Vector2(-18f, 0f), bowl + new Vector2(-8f, 8f), OrchardPalette.AllyIron * k, OrchardPalette.Ink * k, 6f);
        OrchardPx.WorldOutlinedLine(sb, ground + new Vector2(18f, 0f), bowl + new Vector2(8f, 8f), OrchardPalette.AllyIron * k, OrchardPalette.Ink * k, 6f);
        OrchardPx.WorldOutlinedBox(sb, bowl, 36f, 14f, OrchardPalette.AllyIron * k, OrchardPalette.Ink * k);
        OrchardPx.WorldBox(sb, bowl - new Vector2(0f, 4f), 30f, 4f, OrchardPalette.AllyGold * k);

        if (lit)
        {
            // Purifying golden-cyan flame plume
            float fh = 24f + flicker * 5f;
            OrchardPx.WorldOutlinedBox(sb, bowl - new Vector2(0f, 14f), 20f, fh, OrchardPalette.FlameMid * k, OrchardPalette.Ink * k);
            OrchardPx.WorldBox(sb, bowl - new Vector2(0f, 12f), 12f, fh * 0.72f, OrchardPalette.FlameCore * (k * BattleEffects.Flash));
            OrchardPx.WorldBox(sb, bowl - new Vector2(0f, 18f + flicker * 3f), 6f, 10f, OrchardPalette.MedicCyan * k);
            Lighting.AddLight(bowl - Vector2.UnitY * 14f, OrchardPalette.FlameMid.ToVector3() * (0.85f * k));
        }
        else if (choked)
        {
            // Tangled olive blight roots clamping the extinguished brazier!
            OrchardPx.WorldOutlinedLine(sb, ground + new Vector2(-24f, 0f), bowl + new Vector2(12f, -10f), OrchardPalette.BlightMid * k, OrchardPalette.Ink * k, 6f);
            OrchardPx.WorldOutlinedLine(sb, ground + new Vector2(24f, 0f), bowl + new Vector2(-12f, -10f), OrchardPalette.BlightDark * k, OrchardPalette.Ink * k, 6f);
            OrchardPx.WorldBox(sb, bowl - new Vector2(0f, 8f), 14f, 6f, OrchardPalette.BlightBright * (0.65f * k));
        }
    }

    private static void DrawRootSpikes(SpriteBatch sb, OrchardSystem sys)
    {
        for (int i = 0; i < OrchardSystem.MaxSpikes; i++)
        {
            ref readonly var sp = ref sys.Spikes[i];
            if (!sp.Active) continue;

            if (sp.Age < OrchardRootSpike.TelegraphTicks)
            {
                // Crisp, high-contrast ground fissure & brackets before eruption
                float p = sp.TelegraphProgress;
                Color warn = Color.Lerp(OrchardPalette.DangerAmber, OrchardPalette.DangerCrimson, p);
                EngineEffects.GroundBrackets(sp.Base, OrchardRootSpike.HalfWidth + 6f, 22f + p * 26f, warn * (0.65f + 0.35f * p), 3f);
                OrchardPx.WorldBox(sb, sp.Base - new Vector2(0f, 3f), OrchardRootSpike.HalfWidth * 2f * p, 6f, warn * 0.9f);
                // Rising warning spear indicator
                OrchardPx.WorldLine(sb, sp.Base, sp.Base - new Vector2(0f, 30f + p * 95f), warn * (0.35f + 0.35f * p), 4f);
            }
            else
            {
                float h = OrchardRootSpike.MaxHeight * sp.EruptHeightFactor;
                if (h < 8f) continue;
                Vector2 tip = sp.Base - new Vector2(0f, h);
                OrchardPx.WorldOutlinedLine(sb, sp.Base + new Vector2(-10f, 0f), tip, OrchardPalette.BarkMid, OrchardPalette.Ink, 12f);
                OrchardPx.WorldOutlinedLine(sb, sp.Base + new Vector2(10f, 0f), tip, OrchardPalette.BlightDark, OrchardPalette.Ink, 10f);
                OrchardPx.WorldLine(sb, sp.Base, tip, OrchardPalette.BlightBright, 4f);
                OrchardPx.WorldOutlinedBox(sb, tip, 12f, 12f, OrchardPalette.DangerAmber, OrchardPalette.Ink, MathHelper.PiOver4);
                if (sp.Variant == 1)
                {
                    // Twin side barbs
                    Vector2 mid = sp.Base - new Vector2(0f, h * 0.55f);
                    OrchardPx.WorldOutlinedLine(sb, mid, mid + new Vector2(-24f, -18f), OrchardPalette.BlightMid, OrchardPalette.Ink, 6f);
                    OrchardPx.WorldOutlinedLine(sb, mid, mid + new Vector2(24f, -18f), OrchardPalette.BlightMid, OrchardPalette.Ink, 6f);
                }
            }
        }
    }

    private static void DrawSkyColumns(SpriteBatch sb, OrchardSystem sys)
    {
        // Drawn in world-space so telegraph rails remain 100% readable even if ShowBattleSky is OFF!
        for (int i = 0; i < OrchardSystem.MaxSkyColumns; i++)
        {
            ref readonly var col = ref sys.SkyColumns[i];
            if (!col.Active) continue;

            Vector2 top = new(col.WorldX, sys.Center.Y - 620f);
            Vector2 bot = new(col.WorldX, sys.Center.Y + 40f);

            if (!col.IsStriking && col.Age < OrchardSkyColumn.TelegraphTicks)
            {
                float p = col.TelegraphProgress;
                Color c = Color.Lerp(OrchardPalette.GlassLight, OrchardPalette.DangerAmber, p);
                OrchardPx.WorldLine(sb, top, bot, c * (0.10f + 0.14f * p), OrchardSkyColumn.HalfWidth * 2f);
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector2 off = new(s * OrchardSkyColumn.HalfWidth, 0f);
                    OrchardPx.WorldLine(sb, top + off, bot + off, c * (0.65f + 0.35f * p), p > 0.72f ? 4f : 2f);
                }
                EngineEffects.GroundBrackets(new Vector2(col.WorldX, sys.Center.Y), OrchardSkyColumn.HalfWidth, 32f, c, 3f);
            }
            else if (col.IsStriking)
            {
                float fade = 1f - (col.Age - OrchardSkyColumn.TelegraphTicks) / (float)OrchardSkyColumn.StrikeTicks;
                Color beam = OrchardPalette.GlassLight * (0.26f * fade * BattleEffects.Flash);
                OrchardPx.WorldLine(sb, top, bot, beam, OrchardSkyColumn.HalfWidth * 1.85f);
                OrchardPx.WorldLine(sb, top, bot, OrchardPalette.DangerAmber * (0.55f * fade), 8f);
            }
        }
    }

    private static void DrawPhase4Allies(SpriteBatch sb, OrchardSystem sys)
    {
        float flash = BattleEffects.Flash;
        for (int i = 0; i < OrchardSystem.MaxAllies; i++)
        {
            ref readonly var a = ref sys.Allies[i];
            if (!a.Active) continue;

            // Drop-pod atmospheric descent trail
            if (a.State == 0)
            {
                Vector2 trailTop = a.Pos - new Vector2(0f, 180f);
                OrchardPx.WorldLine(sb, trailTop, a.Pos, OrchardPalette.FlameMid * 0.75f, 14f);
                OrchardPx.WorldLine(sb, trailTop, a.Pos, OrchardPalette.FlameCore * flash, 6f);
                OrchardPx.WorldOutlinedBox(sb, a.Pos, 28f, 36f, OrchardPalette.AllyIron, OrchardPalette.Ink);
                continue;
            }

            Vector2 feet = a.Pos;
            int dir = a.Dir == 0 ? 1 : a.Dir;

            if (a.Role == 2)
            {
                // Apothecary Medic Unit + Rotating Cyan Triage Sanctuary Dome
                EngineEffects.GroundEllipse(feet - Vector2.UnitY * 4f, OrchardSystem.MedicCleanseRadius, 22f,
                    OrchardPalette.MedicCyan * 0.78f, 3f, 28);
                BattleEffects.Ring(feet - Vector2.UnitY * 26f, 44f + MathF.Sin(Main.GameUpdateCount * 0.12f) * 4f,
                    OrchardPalette.MedicCore * 0.45f, 2f, 18);

                // Armored white-cyan Apothecary silhouette (original 2x2 pixel figure)
                OrchardPx.WorldOutlinedBox(sb, feet - new Vector2(0f, 12f), 18f, 22f, OrchardPalette.AllyIron, OrchardPalette.Ink); // greaves
                OrchardPx.WorldOutlinedBox(sb, feet - new Vector2(0f, 32f), 24f, 22f, OrchardPalette.MedicCore, OrchardPalette.Ink); // white torso
                OrchardPx.WorldBox(sb, feet - new Vector2(0f, 32f), 14f, 4f, OrchardPalette.MedicCyan);
                OrchardPx.WorldBox(sb, feet - new Vector2(0f, 32f), 4f, 14f, OrchardPalette.MedicCyan);
                OrchardPx.WorldOutlinedBox(sb, feet - new Vector2(0f, 48f), 14f, 14f, OrchardPalette.MedicCore, OrchardPalette.Ink); // helm
                OrchardPx.WorldBox(sb, feet - new Vector2(-dir * 3f, 48f), 6f, 4f, OrchardPalette.MedicCyan); // visor
                // Dorsal triage lamp emitting sanctuary beam
                Vector2 lamp = feet - new Vector2(dir * 10f, 58f);
                OrchardPx.WorldOutlinedLine(sb, feet - new Vector2(dir * 6f, 42f), lamp, OrchardPalette.AllyPlate, OrchardPalette.Ink, 4f);
                OrchardPx.WorldOutlinedBox(sb, lamp, 10f, 10f, OrchardPalette.MedicCyan, OrchardPalette.Ink);
                Lighting.AddLight(lamp, OrchardPalette.MedicCyan.ToVector3() * 0.95f);

                // Visible cyan healing beam to local player if inside triage radius
                if (Main.LocalPlayer.active && !Main.LocalPlayer.dead
                    && Main.LocalPlayer.DistanceSQ(feet) <= OrchardSystem.MedicCleanseRadius * OrchardSystem.MedicCleanseRadius)
                {
                    EngineEffects.PixelBeam(lamp, Main.LocalPlayer.Center, OrchardPalette.MedicCyan, OrchardPalette.MedicCore, 5f, 0.85f);
                }
            }
            else
            {
                // Flamethrower Vanguard Heavy Trooper (dark iron + promethium canisters + roaring flame jet)
                OrchardPx.WorldOutlinedBox(sb, feet - new Vector2(0f, 12f), 20f, 22f, OrchardPalette.AllyIron, OrchardPalette.Ink); // legs
                OrchardPx.WorldOutlinedBox(sb, feet - new Vector2(dir * 12f, 36f), 10f, 24f, OrchardPalette.FlameDeep, OrchardPalette.Ink); // fuel tank
                OrchardPx.WorldBox(sb, feet - new Vector2(dir * 12f, 36f), 4f, 16f, OrchardPalette.FlameMid);
                OrchardPx.WorldOutlinedBox(sb, feet - new Vector2(0f, 32f), 26f, 24f, OrchardPalette.AllyPlate, OrchardPalette.Ink); // chest
                OrchardPx.WorldBox(sb, feet - new Vector2(-dir * 6f, 38f), 10f, 8f, OrchardPalette.AllyGold); // pauldron trim
                OrchardPx.WorldOutlinedBox(sb, feet - new Vector2(0f, 50f), 14f, 14f, OrchardPalette.AllyIron, OrchardPalette.Ink); // helm
                OrchardPx.WorldBox(sb, feet - new Vector2(-dir * 3f, 50f), 6f, 4f, OrchardPalette.FlameCore); // amber visor

                // Heavy flamer barrel pointing toward Aim
                Vector2 shoulder = feet - new Vector2(-dir * 4f, 34f);
                Vector2 aimDir = (a.Aim - shoulder).SafeNormalize(new Vector2(dir, -0.2f));
                Vector2 muzzle = shoulder + aimDir * 28f;
                OrchardPx.WorldOutlinedLine(sb, shoulder, muzzle, OrchardPalette.AllyIron, OrchardPalette.Ink, 8f);
                OrchardPx.WorldBox(sb, muzzle, 8f, 8f, OrchardPalette.FlameMid);

                // Roaring Promethium Overload beam into the Colossus!
                if (a.State == 3)
                {
                    float power = MathHelper.Clamp(1f - a.Tick / 48f, 0.2f, 1f);
                    EngineEffects.PixelBeam(muzzle, a.Aim, OrchardPalette.FlameMid, OrchardPalette.FlameCore, 18f * power, power);
                    Lighting.AddLight(muzzle, OrchardPalette.FlameMid.ToVector3() * 1.15f);
                }
                else if (a.State == 2)
                {
                    Vector2 jetEnd = muzzle + aimDir * 96f;
                    EngineEffects.PixelBeam(muzzle, jetEnd, OrchardPalette.FlameMid, OrchardPalette.FlameCore, 10f, 0.85f);
                    Lighting.AddLight(muzzle, OrchardPalette.FlameMid.ToVector3() * 0.85f);
                }
            }
        }
    }
}

/// <summary>
/// Thematic HUD for the Orchard encounter: displays Phase, Virulent Rot Attrition meter,
/// actionable counterplay prompt, Phase IV real Annihilation Timer, and subtle perimeter
/// conservatory-vine distortion corners during Phase III–IV space distortion (never blocks input).
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class OrchardHud : ModSystem
{
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int i = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (i >= 0)
            layers.Insert(i, new LegacyGameInterfaceLayer("Warhammer40kMod: Orchard HUD", Draw, InterfaceScaleType.UI));
    }

    private static bool Draw()
    {
        var sys = OrchardSystem.Instance;
        if (!sys.LocalInRange || Main.hideUI || Main.playerInventory || Main.drawingPlayerChat
            || Main.mapFullscreen || Main.ingameOptionsWindow
            || ModContent.GetInstance<ManualSystem>()?.Open == true
            || ModContent.GetInstance<DebugPanelSystem>()?.Open == true
            || ModContent.GetInstance<DoctrineUISystem>()?.Open == true)
            return true;

        int w = Main.screenWidth;
        int h = Main.screenHeight;
        if (w < 440 || h < 320) return true;

        SpriteBatch sb = Main.spriteBatch;

        // 1. Subtle Phase III–IV thematic conservatory-vine perimeter distortion (zero input/UI interference!)
        if (sys.Phase >= 3 && !sys.Ending && !BattleEffects.Reduced)
        {
            float breathAlpha = sys.BreathState == OrchardBreath.Inhale ? 0.36f
                : sys.BreathState == OrchardBreath.Exhale ? 0.44f : 0.18f;
            Color cornerCol = sys.BreathState == OrchardBreath.Exhale ? OrchardPalette.DangerAmber : OrchardPalette.GlassMid;
            DrawDistortionCorners(sb, w, h, cornerCol * (breathAlpha * sys.Fade));
        }

        // 2. Main compact Orchard telemetry card (anchored bottom-left above chat margin, avoids boss bar)
        Player p = Main.LocalPlayer;
        var op = p.GetModPlayer<OrchardPlayer>();
        int panelW = Math.Clamp(w / 4, 260, 340);
        int panelH = sys.Phase >= 4 && sys.Stage == OrchardStage.Combat ? 104 : 84;
        int x = 18;
        int y = BattleControls.Top(h);

        Color frameAccent = sys.Stage == OrchardStage.Victory ? Color.Gold
            : sys.ExposedTicks > 0 ? OrchardPalette.MedicCyan
            : op.Rot >= 65f ? OrchardPalette.DangerCrimson
            : OrchardPalette.BlightBright;

        TacticalChrome.ChamferedFrame(sb, new Rectangle(x, y, panelW, panelH), frameAccent);

        int innerX = x + 12;
        int innerW = panelW - 24;

        // Top row: Title + Phase badge
        string title = Words.Text("Ascension.Orchard.Title");
        string phaseTag = sys.Stage switch
        {
            OrchardStage.Intro => Words.Text("Ascension.Orchard.TagIntro"),
            OrchardStage.Victory => Words.Text("Ascension.Orchard.TagWin"),
            OrchardStage.Withdrawal => Words.Text("Ascension.Orchard.TagWithdraw"),
            _ => Words.Text("Ascension.Orchard.TagPhase", sys.Phase)
        };
        TacticalChrome.FittedText(sb, title, new Vector2(innerX, y + 16), TacticalChrome.GoldText, innerW - 84, 17, 0.82f);
        TacticalChrome.FittedText(sb, phaseTag, new Vector2(x + panelW - 12, y + 16), frameAccent, 80, 16, 0.74f, 0.46f, 1f);

        // Middle row: Virulent Rot Attrition Bar
        float rotRatio = MathHelper.Clamp(op.Rot / 100f, 0f, 1f);
        Color rotCol = op.CleansedTicks > 0 ? OrchardPalette.MedicCyan
            : op.Rot >= 65f ? OrchardPalette.DangerCrimson
            : op.Rot >= 30f ? OrchardPalette.DangerAmber
            : OrchardPalette.BlightMid;

        string rotLabel = op.CleansedTicks > 0
            ? Words.Text("Ascension.Orchard.HudCleansed", (int)MathF.Round(op.Rot))
            : Words.Text("Ascension.Orchard.HudRot", (int)MathF.Round(op.Rot));
        TacticalChrome.FittedText(sb, rotLabel, new Vector2(innerX, y + 35), rotCol, innerW, 15, 0.72f);
        TacticalChrome.GaugeBar(sb, new Rectangle(innerX, y + 45, innerW, 8), rotRatio, rotCol);

        // Tactical hint row
        string tip = BuildTip(sys, op);
        TacticalChrome.FittedText(sb, tip, new Vector2(innerX, y + 66), TacticalChrome.Parchment, innerW, 15, 0.72f);

        // Phase IV Real Annihilation Timer bar!
        if (sys.Phase >= 4 && sys.Stage == OrchardStage.Combat && sys.AnnihilationMax > 0)
        {
            int sec = Math.Max(0, (sys.AnnihilationTicks + 59) / 60);
            float tRatio = MathHelper.Clamp(sys.AnnihilationTicks / (float)sys.AnnihilationMax, 0f, 1f);
            Color tCol = sec <= 15 ? OrchardPalette.DangerCrimson : OrchardPalette.FlameMid;
            string tLabel = Words.Text("Ascension.Orchard.HudTimer", sec / 60, sec % 60);
            TacticalChrome.FittedText(sb, tLabel, new Vector2(innerX, y + 83), tCol, innerW, 14, 0.72f);
            TacticalChrome.GaugeBar(sb, new Rectangle(innerX, y + 92, innerW, 6), tRatio, tCol);
        }

        return true;
    }

    private static string BuildTip(OrchardSystem sys, OrchardPlayer op)
    {
        if (sys.Away > 0 && !sys.Ending)
            return Words.Text("Ascension.Orchard.TipReturn", Math.Max(0, (OrchardSystem.AwayLimit - sys.Away + 59) / 60));
        if (sys.Stage == OrchardStage.Intro)
            return Words.Text(Conquest.Won(OrchardSystem.WinBit) ? "Ascension.Orchard.TipIntroSkip" : "Ascension.Orchard.TipIntro");
        if (sys.Stage == OrchardStage.Victory)
            return Words.Text("Ascension.Orchard.TipVictory");
        if (sys.ExposedTicks > 0)
            return Words.Text("Ascension.Orchard.TipExposed", (sys.ExposedTicks + 59) / 60);
        if (op.Rot >= 55f)
            return Words.Text(sys.Phase >= 4 ? "Ascension.Orchard.TipCleanseMedic" : "Ascension.Orchard.TipCleanseBrazier");
        if (sys.CountActiveHeartPods() > 0)
            return Words.Text(sys.Phase >= 4 ? "Ascension.Orchard.TipPodsP4" : "Ascension.Orchard.TipPods");
        return sys.Phase switch
        {
            1 => Words.Text("Ascension.Orchard.TipP1"),
            2 => Words.Text("Ascension.Orchard.TipP2"),
            3 => Words.Text("Ascension.Orchard.TipP3"),
            _ => Words.Text("Ascension.Orchard.TipP4")
        };
    }

    private static void DrawDistortionCorners(SpriteBatch sb, int w, int h, Color c)
    {
        int arm = Math.Clamp(w / 14, 48, 96);
        int thick = 4;
        // Top-left & Top-right conservatory iron corner veins
        OrchardPx.ScreenRect(sb, 0, 0, arm, thick, c, 2f);
        OrchardPx.ScreenRect(sb, 0, 0, thick, arm, c, 2f);
        OrchardPx.ScreenRect(sb, w - arm, 0, arm, thick, c, 2f);
        OrchardPx.ScreenRect(sb, w - thick, 0, thick, arm, c, 2f);
        // Bottom-left & Bottom-right
        OrchardPx.ScreenRect(sb, 0, h - thick, arm, thick, c, 2f);
        OrchardPx.ScreenRect(sb, 0, h - arm, thick, arm, c, 2f);
        OrchardPx.ScreenRect(sb, w - arm, h - thick, arm, thick, c, 2f);
        OrchardPx.ScreenRect(sb, w - thick, h - arm, thick, arm, c, 2f);
    }
}

/// <summary>
/// Boss-specific map icon for the Orchard arena and Colossus (respects map fog, offscreen clip &amp; scale).
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class OrchardMapLayer : ModMapLayer
{
    public override void Draw(ref MapOverlayDrawContext context, ref string text)
    {
        var sys = OrchardSystem.Instance;
        if (Main.gameMenu || sys == null || !sys.Active || sys.Ending) return;

        NPC boss = sys.BossNpc;
        Vector2 markWorld = boss?.Center ?? sys.Center;
        BastionCartography.DrawDomainMarker(
            ref context,
            ref text,
            BastionDomainIcon.Orchard,
            markWorld,
            sys.Center,
            OrchardSystem.ArenaRadius + 420f,
            "Ascension.Orchard.Title",
            boss);
    }
}
