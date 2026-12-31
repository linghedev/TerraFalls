using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Relics;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Common.Graphics;

public sealed class WalkerLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => PlayerDrawLayers.AfterLastVanillaLayer;
    public override bool GetDefaultVisibility(PlayerDrawSet d) => !d.headOnlyRender &&
        d.drawPlayer.GetModPlayer<WalkerPilot>().Model != Order.None;

    protected override void Draw(ref PlayerDrawSet d)
    {
        var p = d.drawPlayer;
        var pilot = p.GetModPlayer<WalkerPilot>();
        if (pilot.Model == Order.None || d.shadow > 0 || d.headOnlyRender) return;

        var t = FieldArt.Get(pilot.Heavy ? "ImperialKnight" : "Dreadnought");
        int frame = pilot.Descent > 0 ? 7
            : pilot.DropSlamming ? 7
            : pilot.Recoil > 0 ? 8
            : p.immune && p.immuneTime > 27 ? 9
            : p.velocity.Y != 0 ? 3
            : Math.Abs(p.velocity.X) > .15f ? pilot.Stride : 0;

        Vector2 foot = d.Position + new Vector2(p.width * .5f, p.height - pilot.Height + p.gfxOffY);
        var src = t.Frame(1, 10, 0, frame);
        var color = Color.Lerp(Lighting.GetColor(p.Center.ToTileCoordinates()), Color.White, .56f);
        if (frame == 9) color = Color.Lerp(color, Color.OrangeRed, .37f);
        if (pilot.Timer < 180 && pilot.Timer % 26 < 8) color = Color.Lerp(color, Color.Orange, .26f);

        var origin = new Vector2(src.Width * .5f, src.Height);
        int face = pilot.Facing;
        var flip = face == -1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        // Procedural weight: touchdown/landing knee-squash, stride bob, movement lean, and weapon recoil kickback.
        Vector2 scale = Vector2.One;
        float rotation = 0f;
        Vector2 offset = Vector2.Zero;

        if (!EngineEffects.LegacyEffects)
        {
            if (pilot.LandSquash > 0)
            {
                float s = pilot.LandSquash / (pilot.Heavy ? 20f : 15f);
                float wave = MathF.Sin(s * MathHelper.Pi);
                scale.Y = 1f - (pilot.Heavy ? .11f : .09f) * wave;
                scale.X = 1f + (pilot.Heavy ? .08f : .06f) * wave;
            }
            if (pilot.Driving)
            {
                float speedNorm = MathHelper.Clamp(p.velocity.X / (pilot.Heavy ? 5.8f : 7.3f), -1f, 1f);
                if (p.velocity.Y == 0f && Math.Abs(p.velocity.X) > .25f)
                {
                    float strideSin = MathF.Abs(MathF.Sin(pilot.WalkPhase * MathHelper.Pi / 12f));
                    offset.Y -= strideSin * (pilot.Heavy ? 2.4f : 1.8f);
                    rotation += speedNorm * (pilot.Heavy ? .026f : .032f);
                }
                else if (pilot.DropSlamming)
                {
                    scale = new Vector2(.95f, 1.07f);
                    rotation = face * .06f;
                }
                if (pilot.RecoilVisual > .02f)
                {
                    float rk = pilot.RecoilVisual;
                    offset.X -= face * rk * (pilot.Heavy ? 6.5f : 2.6f);
                    rotation -= face * rk * (pilot.Heavy ? .042f : .018f);
                }
            }
        }

        Vector2 drawPos = (foot + offset - Main.screenPosition).Floor();
        d.DrawDataCache.Add(new DrawData(t, drawPos, src, color, rotation, origin, scale, flip, 0));

        if (EngineEffects.LegacyEffects) return;

        Texture2D px = TextureAssets.MagicPixel.Value;

        // Descent retro-thruster flame tongues bolted beneath the walker chassis.
        if (pilot.Descent > 0 && pilot.Descent < 36)
        {
            float burn = 1f - MathF.Abs(pilot.Descent - 18f) / 20f;
            float flicker = .82f + .18f * MathF.Sin(Main.GameUpdateCount * 1.9f);
            float jetH = (pilot.Heavy ? 34f : 24f) * MathHelper.Clamp(burn + .35f, .35f, 1.2f) * flicker;
            Color outer = pilot.Heavy ? new Color(75, 200, 255, 0) : new Color(255, 130, 35, 0);
            Color core = pilot.Heavy ? new Color(220, 250, 255) : new Color(255, 240, 175);
            float spread = pilot.Heavy ? 28f : 18f;
            float yOff = pilot.Heavy ? -16f : -12f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 nozzle = drawPos + new Vector2(side * spread, yOff);
                d.DrawDataCache.Add(new DrawData(px, nozzle, new Rectangle(0, 0, 1, 1),
                    outer * (.72f * BattleEffects.Flash), 0f, new Vector2(.5f, 0f), new Vector2(pilot.Heavy ? 12f : 8f, jetH), SpriteEffects.None, 0));
                d.DrawDataCache.Add(new DrawData(px, nozzle, new Rectangle(0, 0, 1, 1),
                    core * .92f, 0f, new Vector2(.5f, 0f), new Vector2(pilot.Heavy ? 4f : 4f, jetH * .6f), SpriteEffects.None, 0));
            }
        }

        // Hot weapon barrel thermal glow + Knight capacitor recharge glow.
        if (pilot.Driving && pilot.Heat > 20)
        {
            float hk = MathHelper.Clamp((pilot.Heat - 20f) / 80f, 0f, 1f);
            float pulse = .85f + .15f * MathF.Sin(Main.GameUpdateCount * .35f);
            Vector2 barrelTip = drawPos + new Vector2((pilot.Heavy ? 72f : 54f) * face, pilot.Heavy ? -90f : -46f);
            Color glow = pilot.Heavy
                ? Color.Lerp(new Color(40, 180, 255), new Color(210, 250, 255), hk)
                : Color.Lerp(new Color(220, 70, 20), new Color(255, 210, 90), hk);
            int w = pilot.Heavy ? 14 : 10;
            int h = pilot.Heavy ? 6 : 6;
            d.DrawDataCache.Add(new DrawData(px, barrelTip, new Rectangle(0, 0, 1, 1),
                new Color(glow.R, glow.G, glow.B, 0) * (hk * .55f * pulse * BattleEffects.Flash),
                rotation, new Vector2(.5f, .5f), new Vector2(w + 6, h + 6), SpriteEffects.None, 0));
            d.DrawDataCache.Add(new DrawData(px, barrelTip, new Rectangle(0, 0, 1, 1),
                glow * (hk * .78f * pulse),
                rotation, new Vector2(.5f, .5f), new Vector2(w, h), SpriteEffects.None, 0));
        }

        // Knight shoulder missile-pod tube ignition highlight during staggered salvo.
        if (pilot.Driving && pilot.Heavy && pilot.PodFlash > 0)
        {
            float pf = pilot.PodFlash / 5f;
            int col = pilot.PodTube % 3;
            int row = pilot.PodTube / 3;
            Vector2 tubePos = drawPos + new Vector2((-44f + col * 6f) * face, -148f + row * 6f);
            d.DrawDataCache.Add(new DrawData(px, tubePos, new Rectangle(0, 0, 1, 1),
                new Color(255, 195, 70, 0) * (pf * .85f * BattleEffects.Flash), 0f, new Vector2(.5f, .5f), new Vector2(12f, 12f), SpriteEffects.None, 0));
            d.DrawDataCache.Add(new DrawData(px, tubePos, new Rectangle(0, 0, 1, 1),
                Color.LightYellow * pf, 0f, new Vector2(.5f, .5f), new Vector2(6f, 6f), SpriteEffects.None, 0));
        }
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class SupportView : ModSystem
{
    public override void PostDrawTiles()
    {
        if (Main.gameMenu || Main.LocalPlayer.dead) return;
        var local = Main.LocalPlayer;
        var pilot = local.GetModPlayer<WalkerPilot>();
        Order held = !Main.playerInventory && !Main.hideUI && !local.mouseInterface && local.HeldItem.ModItem is FieldToken tok
            ? tok.Command : Order.None;
        bool hasPreview = pilot.Model == Order.None && pilot.MarkTime == 0 && held >= Order.Supply;

        bool anyWalker = pilot.Model != Order.None;
        if (!anyWalker)
        {
            foreach (var pl in Main.ActivePlayers)
            {
                if (pl.GetModPlayer<WalkerPilot>().Model != Order.None) { anyWalker = true; break; }
            }
        }
        if (pilot.MarkTime == 0 && !anyWalker && !hasPreview) return;

        var sb = Main.spriteBatch;
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None,
            RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            // 1. Confirmed / Pending Orbital Strike Designation Corridor (matches exact SupportPulse.OrbitalHalfWidth).
            if (pilot.MarkTime > 0) DrawOrbitalMark(pilot);

            // 2. Pre-use ground corridor preview when holding a ready tactical beacon or walker core.
            if (hasPreview) DrawSupportPreview(local, pilot, held);

            // 3. Active walkers (local + multiplayer allies): muzzle flash, drop-zone telemetry, laser sightline.
            foreach (var pl in Main.ActivePlayers)
            {
                if (pl.dead || pl.DistanceSQ(local.Center) > 2200f * 2200f) continue;
                var wp = pl.GetModPlayer<WalkerPilot>();
                if (wp.Model == Order.None) continue;
                DrawWalkerWorldOverlays(pl, wp, pl.whoAmI == Main.myPlayer);
            }
        }
        finally { sb.End(); }
    }

    private static void DrawOrbitalMark(WalkerPilot pilot)
    {
        Vector2 pad = pilot.Mark - Vector2.UnitY * 3f;
        float half = SupportPulse.OrbitalHalfWidth;
        float ratio = MathHelper.Clamp(pilot.MarkTime / 480f, 0f, 1f);
        float turn = pilot.MarkTime * .045f;
        float pulse = .72f + .28f * MathF.Sin(Main.GameUpdateCount * .22f);

        // Twin boundary rails matching exact Orbital damage column width.
        Vector2 sky = pad - Vector2.UnitY * 360f;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 bx = Vector2.UnitX * (side * half);
            BattleEffects.Line(pad + bx, sky + bx, Color.Gold * (.52f * pulse), 2f);
            for (int i = 0; i < 6; i++)
            {
                float yOff = (i * 44f + (Main.GameUpdateCount * 2) % 44f);
                Vector2 p = pad + bx - Vector2.UnitY * yOff;
                BattleEffects.Line(p, p + new Vector2(-side * 8f, 8f), Color.OrangeRed * .82f, 2f);
            }
        }
        EngineEffects.GroundBrackets(pad, half, 26f, Color.Gold * .9f, 3f);
        BattleEffects.Line(pad - Vector2.UnitX * half, pad + Vector2.UnitX * half, Color.OrangeRed * .9f, 4f);
        BattleEffects.Line(pad - Vector2.UnitY * 220f, pad, Color.OrangeRed * .75f, 2f);

        // Center reticle + live confirmation countdown arc.
        Vector2 mark = pad - Vector2.UnitY * 32f;
        BattleEffects.Sight(mark, 44f + MathF.Sin(turn) * 5f, Color.Gold, turn);
        BattleEffects.Ring(mark, 54f, Color.OrangeRed * .9f, 3f, 24, -MathHelper.PiOver2, MathHelper.TwoPi * ratio);
    }

    private static void DrawSupportPreview(Player player, WalkerPilot pilot, Order held)
    {
        if (EngineEffects.LegacyEffects) return;
        bool core = held is Order.Dreadnought or Order.Knight;
        int cd = core ? pilot.Refit : pilot.RadioDelay;
        if (cd > 0 || !player.ZoneOverworldHeight) return;

        if (core)
        {
            bool heavy = held == Order.Knight;
            bool ok = player.gravDir == 1 && !player.mount.Active;
            Color hue = ok ? (heavy ? Color.Gold : Color.DeepSkyBlue) * .45f : Color.OrangeRed * .4f;
            EngineEffects.GroundBrackets(player.Bottom - Vector2.UnitY * 2f, heavy ? 52f : 38f, heavy ? 32f : 22f, hue, 2f);
            return;
        }

        Vector2 mouse = Main.MouseWorld;
        bool inRange = player.DistanceSQ(mouse) <= 940f * 940f && mouse.Y <= Main.worldSurface * 16f + 120f;
        bool pod = held == Order.Supply;
        Vector2 floor = mouse;
        bool validGround = inRange && Crusade.Ground(mouse, out floor, pod ? 66 : 12, pod ? 86 : 20, 12, 44);
        Vector2 at = validGround ? floor - Vector2.UnitY * 3f : mouse;
        Color c = validGround
            ? (held == Order.Orbital ? Color.OrangeRed : held == Order.Airstrike ? Color.Orange : Color.Gold) * .52f
            : Color.IndianRed * .35f;

        if (held == Order.Orbital)
        {
            float half = SupportPulse.OrbitalHalfWidth;
            EngineEffects.GroundBrackets(at, half, 24f, c, 2f);
            BattleEffects.Line(at - Vector2.UnitX * half, at + Vector2.UnitX * half, c * .8f, 2f);
            BattleEffects.Line(at - Vector2.UnitY * 140f, at, c * .65f, 2f);
        }
        else if (held == Order.Airstrike)
        {
            float half = 224f;
            EngineEffects.GroundBrackets(at, half, 18f, c, 2f);
            BattleEffects.Line(at - Vector2.UnitX * half, at + Vector2.UnitX * half, c * .75f, 2f);
            for (int lane = 0; lane < 8; lane++)
            {
                float lx = (lane - 3.5f) * 64f;
                BattleEffects.Line(at + new Vector2(lx, -10f), at + new Vector2(lx, 2f), c, 2f);
            }
        }
        else if (held == Order.Supply)
        {
            EngineEffects.GroundBrackets(at, 36f, 20f, c, 2f);
            BattleEffects.Line(at - Vector2.UnitY * 90f, at, c * .65f, 2f);
        }
    }

    private static void DrawWalkerWorldOverlays(Player pl, WalkerPilot wp, bool isLocal)
    {
        // Drop-zone telemetry beacon while descending.
        if (wp.Descent > 0)
        {
            float progress = 1f - wp.Descent / (float)WalkerPilot.FallTime;
            float half = wp.Heavy ? 56f : 42f;
            Color hue = wp.Heavy ? Color.Gold : Color.DeepSkyBlue;
            Vector2 pad = pl.Bottom - Vector2.UnitY * 3f;
            EngineEffects.GroundBrackets(pad, half, 24f, hue * .88f, 2f);
            EngineEffects.GroundEllipse(pad, half * (1.25f - .35f * progress), 12f, hue * .78f, 2f, 20);
            BattleEffects.Line(pad - Vector2.UnitY * wp.Height, pad, hue * .42f, 2f);
            BattleEffects.Sight(pad - Vector2.UnitY * 14f, 48f - 14f * progress, Color.Gold, wp.Descent * .08f);
            return;
        }

        // Exact muzzle-aligned angular muzzle flash.
        Vector2 muzzle = wp.GetMuzzle(out Vector2 aimDir, out Vector2 recoilShift);
        if (!EngineEffects.LegacyEffects && wp.MuzzleFlash > 0)
        {
            float k = wp.MuzzleFlash / (wp.Heavy ? 6f : 3f);
            if (wp.Heavy)
                EngineEffects.MuzzleFlash(muzzle + recoilShift, aimDir, Color.DeepSkyBlue, Color.LightCyan, 42f, 12f, k);
            else
                EngineEffects.MuzzleFlash(muzzle + recoilShift, aimDir, Color.OrangeRed, Color.LightYellow, 24f, 8f, k);
        }

        // Local pilot firing-axis sightline & dynamic reticle.
        if (isLocal && wp.Driving && !Main.playerInventory && !Main.hideUI && !pl.mouseInterface)
        {
            float aimLen = Math.Min(Vector2.Distance(muzzle, Main.MouseWorld), 420f);
            Vector2 end = Targeting.End(muzzle, aimDir, aimLen);
            Color opticColor = wp.Heavy ? Color.Cyan : Color.Gold;
            if (!EngineEffects.LegacyEffects)
            {
                BattleEffects.Line(muzzle + aimDir * 10f, end, opticColor * .22f, 2f);
                // Small muzzle origin tick verifying alignment.
                EngineEffects.PixelBox(muzzle + aimDir * 6f, 4, 4, opticColor * .55f);
            }
            bool canFire = wp.Battery >= (wp.Heavy ? 155 : 32);
            Color retColor = canFire ? opticColor : Color.OrangeRed;
            float spread = 19f + wp.RecoilVisual * (wp.Heavy ? 9f : 4f);
            BattleEffects.Sight(Main.MouseWorld, spread, retColor, Main.GameUpdateCount * .022f);
            if (!EngineEffects.LegacyEffects && wp.Heavy && wp.PrimaryReloadRatio < .99f)
            {
                BattleEffects.Ring(Main.MouseWorld, spread + 7f, Color.Aqua * .78f, 2f, 18,
                    -MathHelper.PiOver2, MathHelper.TwoPi * wp.PrimaryReloadRatio);
            }
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int i = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (i >= 0) layers.Insert(i, new LegacyGameInterfaceLayer("Warhammer40kMod: Support", DrawHud, InterfaceScaleType.UI));
    }

    private static bool HasActiveBossBar()
    {
        if (TheatreSky.CommanderIndex >= 0) return true;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && n.boss) return true;
        }
        return false;
    }

    private static bool DrawHud()
    {
        var p = Main.LocalPlayer;
        if (Main.hideUI || Main.gameMenu || p.dead || Main.playerInventory
            || Main.drawingPlayerChat || Main.mapFullscreen || Main.ingameOptionsWindow)
            return true;

        var pilot = p.GetModPlayer<WalkerPilot>();
        bool walker = pilot.Model != Order.None;
        Order held = p.HeldItem.ModItem is FieldToken token ? token.Command : Order.None;
        bool core = held == Order.Knight || held == Order.Dreadnought;
        int cd = core ? pilot.Refit : pilot.RadioDelay;
        if (!walker && pilot.MarkTime <= 0 && (cd <= 0 || held < Order.Supply)) return true;

        // Inside InterfaceScaleType.UI, Terraria's PlayerInput.SetZoom_UI() has already scaled
        // Main.screenWidth and Main.screenHeight by Main.UIScale and bound Main.UIScaleMatrix.
        int uiW = Main.screenWidth;
        int uiH = Main.screenHeight;
        float hudScale = uiW < 960 ? 0.88f : (uiW < 1080 ? 0.94f : 1f);

        int panelW = walker
            ? SupportHudChrome.Snap2(218f * hudScale)
            : (pilot.MarkTime > 0 ? SupportHudChrome.Snap2(212f * hudScale) : SupportHudChrome.Snap2(198f * hudScale));
        int panelH = walker
            ? SupportHudChrome.Snap2(68f * hudScale)
            : (pilot.MarkTime > 0 ? SupportHudChrome.Snap2(38f * hudScale) : SupportHudChrome.Snap2(30f * hudScale));

        const int margin = 16;
        int x = SupportHudChrome.Snap2(Math.Max(8, uiW - panelW - margin));
        int y = SupportHudChrome.Snap2(Math.Max(8, uiH - panelH - margin));

        // Keep strictly clear of the bottom-center Boss HP bar (and CommandBar if present).
        if (HasActiveBossBar())
        {
            int bossRight = uiW / 2 + 236;
            if (x < bossRight + 8)
            {
                int availableRight = uiW - (bossRight + 8) - margin;
                if (availableRight >= 176)
                {
                    panelW = SupportHudChrome.Snap2(availableRight);
                    x = SupportHudChrome.Snap2(uiW - panelW - margin);
                }
                else
                {
                    int lift = TheatreSky.CommanderIndex >= 0 ? 112 : 70;
                    y = SupportHudChrome.Snap2(Math.Max(8, uiH - panelH - lift));
                }
            }
        }

        var b = Main.spriteBatch;
        int innerX = x + 8;
        int innerW = panelW - 16;

        // --- Support readout (Orbital confirmation or radio/refit cooldown) ---
        if (!walker)
        {
            bool confirming = pilot.MarkTime > 0;
            string label = confirming
                ? Words.Text("Support.Confirm", (pilot.MarkTime + 59) / 60)
                : Words.Text(core ? "Support.Refit" : "Support.Recharging", (cd + 59) / 60);
            Color accent = confirming ? SupportHudChrome.AlertCrimson : SupportHudChrome.GoldBright;
            Color textCol = confirming ? new Color(255, 198, 126) : SupportHudChrome.GoldText;

            SupportHudChrome.ChamferedFrame(b, new Rectangle(x, y, panelW, panelH), accent);
            int glyphY = confirming ? y + 7 : y + (panelH - 8) / 2;
            if (confirming)
                SupportHudChrome.DrawReticleGlyph(b, innerX, glyphY, accent);
            else if (core)
                SupportHudChrome.DrawWalkerGlyph(b, innerX, glyphY, held == Order.Knight, SupportHudChrome.GoldMid);
            else
                SupportHudChrome.DrawRadioGlyph(b, innerX, glyphY, SupportHudChrome.GoldMid);

            float textCenterY = confirming ? y + 12f * hudScale : y + panelH * 0.5f;
            SupportHudChrome.FittedText(
                b, label, new Vector2(innerX + 12, textCenterY), textCol,
                innerW - 12, 13f * hudScale, 0.70f * hudScale, 0.48f, 0f);

            if (confirming)
            {
                int barY = y + panelH - 12;
                float ratio = MathHelper.Clamp(pilot.MarkTime / 480f, 0f, 1f);
                Color barCol = Color.Lerp(SupportHudChrome.AlertCrimson, SupportHudChrome.EmberAmber, ratio * 0.45f);
                SupportHudChrome.GaugeBar(b, new Rectangle(innerX, barY, innerW, 6), ratio, barCol, -1f);
            }
            return true;
        }

        // --- Compact Dark-Gold & Cold-Iron Walker Control Panel ---
        Color accentHue = pilot.Heavy ? SupportHudChrome.GoldBright : SupportHudChrome.StormCyan;
        Color frameAccent = pilot.Timer < 180 ? SupportHudChrome.AlertCrimson : accentHue;
        SupportHudChrome.ChamferedFrame(b, new Rectangle(x, y, panelW, panelH), frameAccent);

        int seconds = (pilot.Timer + 59) / 60;
        string title = Words.Text("Support." + pilot.Model) + " " + seconds + "s";

        string special;
        Color specialColor;
        Color tagBorder;
        if (pilot.SalvoActive)
        {
            special = EngineEffects.SafeText("Support.SalvoFiring", "齐射中", "SALVO");
            specialColor = SupportHudChrome.GoldBright;
            tagBorder = SupportHudChrome.GoldBright;
        }
        else if (pilot.DropSlamming)
        {
            special = EngineEffects.SafeText("Support.DropSlam", "空降震地", "DROP SLAM");
            specialColor = SupportHudChrome.StormCyan;
            tagBorder = SupportHudChrome.StormCyan;
        }
        else if (pilot.Secondary > 0)
        {
            special = (Math.Ceiling(pilot.Secondary / 6f) * .1).ToString("0.0") + "s";
            specialColor = SupportHudChrome.SteelMuted;
            tagBorder = SupportHudChrome.SteelSheen;
        }
        else if (!pilot.Heavy && p.velocity.Y != 0f)
        {
            special = EngineEffects.SafeText("Support.DropReady", "空降震地", "DROP SLAM");
            specialColor = SupportHudChrome.StormCyan;
            tagBorder = SupportHudChrome.StormCyan;
        }
        else
        {
            special = Words.Text(pilot.Heavy ? "Support.Missiles" : "Support.Quake");
            bool enough = pilot.Battery >= (pilot.Heavy ? 360 : 250);
            specialColor = enough ? SupportHudChrome.ReadyMint : SupportHudChrome.EmberAmber;
            tagBorder = enough ? SupportHudChrome.ReadyMint * 0.72f : SupportHudChrome.GoldShadow;
        }

        // Row 1: Walker micro-glyph + Name & Timer | Compact special status chip
        int row1Y = SupportHudChrome.Snap2(y + 6);
        SupportHudChrome.DrawWalkerGlyph(b, innerX, row1Y + 2, pilot.Heavy, frameAccent);

        int tagW = SupportHudChrome.Snap2(Math.Min(76f * hudScale, innerW * 0.38f));
        int tagH = SupportHudChrome.Snap2(14f * hudScale);
        int tagX = x + panelW - 8 - tagW;
        SupportHudChrome.StatusTag(b, new Rectangle(tagX, row1Y, tagW, tagH), special, specialColor, tagBorder, 0.62f * hudScale);

        Color titleCol = pilot.Timer < 180 ? SupportHudChrome.AlertCrimson
            : (pilot.Heavy ? SupportHudChrome.GoldText : SupportHudChrome.Parchment);
        SupportHudChrome.FittedText(
            b, title, new Vector2(innerX + 12, row1Y + tagH * 0.5f),
            titleCol, tagX - (innerX + 14), 13f * hudScale, 0.72f * hudScale, 0.48f, 0f);

        // Row 2: Reactor / Battery gauge with secondary-weapon threshold notch
        int batY = SupportHudChrome.Snap2(row1Y + tagH + 3);
        int batH = hudScale < 0.92f ? 8 : 10;
        Color batColor = pilot.Battery < 200 ? SupportHudChrome.AlertCrimson
            : pilot.Battery < (pilot.Heavy ? 360 : 250) ? SupportHudChrome.EmberAmber
            : (pilot.Heavy ? SupportHudChrome.StormCyan : new Color(76, 196, 250));
        SupportHudChrome.GaugeBar(
            b, new Rectangle(innerX, batY, innerW, batH),
            pilot.Battery * 0.001f, batColor, pilot.Heavy ? 0.36f : 0.25f);

        // Row 3: Slim barrel thermal / venting micro-bar
        int heatY = batY + batH + 2;
        int heatH = 6;
        float heatNorm = pilot.Heat * 0.01f;
        Color heatColor = pilot.Venting
            ? new Color(172, 246, 255)
            : pilot.Heavy
                ? Color.Lerp(new Color(74, 128, 174), SupportHudChrome.StormCyan, heatNorm)
                : Color.Lerp(SupportHudChrome.EmberAmber, SupportHudChrome.AlertCrimson, heatNorm);
        SupportHudChrome.GaugeBar(b, new Rectangle(innerX, heatY, innerW, heatH), heatNorm, heatColor, -1f);

        // Subtle metallic divider + Row 4 compact control hint
        int divY = heatY + heatH + 3;
        SupportHudChrome.Divider(b, innerX, divY, innerW);

        var exit = WalkerPilot.ExitBinding;
        float hintCenterY = divY + 2 + (y + panelH - 4 - (divY + 2)) * 0.5f;
        SupportHudChrome.FittedText(
            b, Words.Text("Support.Operate", exit),
            new Vector2(x + panelW * 0.5f, hintCenterY),
            new Color(204, 212, 224), innerW, 12f * hudScale, 0.62f * hudScale, 0.46f, 0.5f);
        return true;
    }
}

// Self-contained 2x2 pixel-snapped dark-gold & cold-iron gothic chrome for walker and support HUDs.
internal static class SupportHudChrome
{
    internal static readonly Color Ink = new(10, 11, 16);
    internal static readonly Color PlateDark = new(18, 21, 30, 234);
    internal static readonly Color PlateTrench = new(10, 12, 19, 244);
    internal static readonly Color SteelSheen = new(56, 65, 82);
    internal static readonly Color SteelMuted = new(146, 158, 178);
    internal static readonly Color GoldShadow = new(92, 66, 24);
    internal static readonly Color GoldMid = new(168, 126, 48);
    internal static readonly Color GoldBright = new(232, 192, 98);
    internal static readonly Color GoldText = new(246, 220, 144);
    internal static readonly Color Parchment = new(232, 226, 212);
    internal static readonly Color ReadyMint = new(146, 238, 172);
    internal static readonly Color StormCyan = new(94, 214, 248);
    internal static readonly Color EmberAmber = new(244, 166, 54);
    internal static readonly Color AlertCrimson = new(238, 76, 56);

    internal static int Snap2(int v) => v & ~1;
    internal static int Snap2(float v) => ((int)MathF.Round(v)) & ~1;

    private static void Px(SpriteBatch sb, int x, int y, int w, int h, Color c)
    {
        if (w <= 0 || h <= 0 || c.A == 0) return;
        sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x, y, w, h), c);
    }

    internal static void ChamferedFrame(SpriteBatch sb, Rectangle r, Color accent)
    {
        int x = Snap2(r.X);
        int y = Snap2(r.Y);
        int w = Snap2(r.Width);
        int h = Snap2(r.Height);
        if (w < 16 || h < 16) return;

        Color ink = Ink * 0.96f;
        Color goldHi = Color.Lerp(GoldBright, accent, 0.28f);

        // Chamfered 2px outer dark ink outline.
        Px(sb, x + 2, y, w - 4, h, ink);
        Px(sb, x, y + 2, w, h - 4, ink);

        // 3-tier dark-gold metallic rim.
        Px(sb, x + 2, y + 2, w - 4, h - 4, GoldShadow);
        Px(sb, x + 4, y + 2, w - 8, 2, GoldMid);
        Px(sb, x + 2, y + 4, 2, h - 8, GoldMid);
        if (w >= 40)
            Px(sb, x + 12, y + 2, w - 24, 2, goldHi * 0.85f);

        // Recessed cold-iron interior plate.
        int ix = x + 4;
        int iy = y + 4;
        int iw = w - 8;
        int ih = h - 8;
        Px(sb, ix, iy, iw, ih, PlateDark);
        Px(sb, ix, iy, iw, 2, SteelSheen * 0.45f);
        Px(sb, ix, iy + ih - 2, iw, 2, ink * 0.72f);

        // 2x2 corner rivets & restrained center-top imperial accent notch.
        Px(sb, x + 2, y + 2, 2, 2, goldHi);
        Px(sb, x + w - 4, y + 2, 2, 2, goldHi);
        Px(sb, x + 2, y + h - 4, 2, 2, GoldMid);
        Px(sb, x + w - 4, y + h - 4, 2, 2, GoldShadow);

        int cx = Snap2(x + w / 2);
        Px(sb, cx - 8, y, 16, 2, ink);
        Px(sb, cx - 6, y + 2, 12, 2, accent * 0.95f);
    }

    internal static void Divider(SpriteBatch sb, int x, int y, int width)
    {
        if (width < 12) return;
        x = Snap2(x);
        y = Snap2(y);
        width = Snap2(width);
        Px(sb, x, y, width, 2, Ink * 0.82f);
        Px(sb, x + 4, y, width - 8, 2, GoldShadow * 0.8f);
        if (width >= 48)
            Px(sb, x + width / 4, y, Snap2(width / 2), 2, GoldMid * 0.7f);
    }

    internal static void GaugeBar(SpriteBatch sb, Rectangle r, float ratio, Color fill, float notch)
    {
        int x = Snap2(r.X);
        int y = Snap2(r.Y);
        int w = Snap2(r.Width);
        int h = Snap2(r.Height);
        if (w < 10 || h < 6) return;

        Px(sb, x, y, w, h, Ink * 0.95f);
        int ix = x + 2;
        int iy = y + 2;
        int iw = w - 4;
        int ih = h - 4;
        Px(sb, ix, iy, iw, ih, PlateTrench);

        float clamped = MathHelper.Clamp(ratio, 0f, 1f);
        int fillW = clamped <= 0.005f ? 0 : Math.Max(2, Snap2(iw * clamped));
        if (fillW > iw) fillW = iw;
        if (fillW > 0)
        {
            Px(sb, ix, iy, fillW, ih, fill);
            if (ih >= 4)
            {
                Px(sb, ix, iy, fillW, 2, Color.Lerp(fill, Color.White, 0.34f));
                Px(sb, ix, iy + ih - 2, fillW, 2, Color.Lerp(fill, Ink, 0.42f));
            }
        }

        if (notch > 0.05f && notch < 0.95f)
        {
            int nx = Snap2(ix + iw * notch);
            if (nx > ix && nx < ix + iw - 2)
            {
                Px(sb, nx, iy, 2, ih, Ink * 0.80f);
                Px(sb, nx, iy, 2, 2, Parchment * 0.72f);
            }
        }
    }

    internal static void StatusTag(SpriteBatch sb, Rectangle r, string label, Color textCol, Color borderCol, float maxScale)
    {
        int x = Snap2(r.X);
        int y = Snap2(r.Y);
        int w = Snap2(r.Width);
        int h = Snap2(r.Height);
        if (w < 14 || h < 10) return;

        Px(sb, x, y, w, h, Ink * 0.94f);
        Px(sb, x + 2, y + 2, w - 4, h - 4, new Color(20, 25, 36, 238));
        Px(sb, x + 2, y + 2, w - 4, 2, borderCol * 0.75f);

        FittedText(sb, label, new Vector2(x + w * 0.5f, y + h * 0.5f), textCol, w - 6, h - 2, maxScale, 0.46f, 0.5f);
    }

    internal static void FittedText(
        SpriteBatch sb, string text, Vector2 anchor, Color color,
        float maxWidth, float maxHeight, float maxScale, float minScale, float alignX)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 4f || color.A == 0) return;
        Vector2 size = FontAssets.MouseText.Value.MeasureString(text);
        if (size.X <= 0.5f || size.Y <= 0.5f) return;

        float scaleW = maxWidth / size.X;
        float scaleH = maxHeight > 0f ? maxHeight / (size.Y * 0.68f) : maxScale;
        float scale = Math.Min(maxScale, Math.Min(scaleW, scaleH));
        scale = Math.Max(minScale, Math.Min(scale, maxScale));
        if (size.X * scale > maxWidth) scale = maxWidth / size.X;

        float x = MathF.Round(anchor.X);
        float y = MathF.Round(anchor.Y + Words.CenterOffset(text) * scale);
        Utils.DrawBorderString(sb, text, new Vector2(x, y), color, scale, alignX, 0.5f);
    }

    // 8x8 2x2-snapped mechanical micro-glyphs (zero external textures).
    internal static void DrawWalkerGlyph(SpriteBatch sb, int x, int y, bool knight, Color accent)
    {
        x = Snap2(x);
        y = Snap2(y);
        if (knight)
        {
            // Knight horned helm & visor crest.
            Px(sb, x, y, 2, 2, GoldBright);
            Px(sb, x + 6, y, 2, 2, GoldBright);
            Px(sb, x + 2, y + 2, 4, 4, accent);
            Px(sb, x + 2, y + 4, 4, 2, StormCyan);
            Px(sb, x + 2, y + 6, 4, 2, GoldShadow);
        }
        else
        {
            // Dreadnought armored sarcophagus & visor slit.
            Px(sb, x, y, 8, 6, SteelSheen);
            Px(sb, x + 2, y, 4, 2, GoldMid);
            Px(sb, x + 2, y + 2, 4, 2, accent);
            Px(sb, x, y + 6, 2, 2, GoldShadow);
            Px(sb, x + 6, y + 6, 2, 2, GoldShadow);
        }
    }

    internal static void DrawReticleGlyph(SpriteBatch sb, int x, int y, Color accent)
    {
        x = Snap2(x);
        y = Snap2(y);
        Px(sb, x + 2, y, 4, 2, accent);
        Px(sb, x + 2, y + 6, 4, 2, accent);
        Px(sb, x, y + 2, 2, 4, accent);
        Px(sb, x + 6, y + 2, 2, 4, accent);
        Px(sb, x + 2, y + 2, 4, 4, GoldBright);
    }

    internal static void DrawRadioGlyph(SpriteBatch sb, int x, int y, Color accent)
    {
        x = Snap2(x);
        y = Snap2(y);
        Px(sb, x + 2, y + 6, 4, 2, SteelSheen);
        Px(sb, x + 2, y + 2, 2, 4, GoldMid);
        Px(sb, x + 4, y, 4, 2, accent);
        Px(sb, x + 6, y + 2, 2, 2, accent * 0.75f);
    }
}
