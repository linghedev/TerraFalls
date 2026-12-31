using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Ascension;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Graphics;

internal static class SuitPixel
{
    // Snap screen coordinates to the 2x2 Terraria physical pixel grid.
    internal static Vector2 Snap2(Vector2 screenPos) =>
        new(MathF.Floor(screenPos.X * 0.5f) * 2f, MathF.Floor(screenPos.Y * 0.5f) * 2f);

    internal static void Rect(ref PlayerDrawSet d, Vector2 screenCenter, int w, int h, Color color, float rot = 0f, int shader = 0)
    {
        if (color.A == 0 || w <= 0 || h <= 0)
            return;
        Vector2 pos = Snap2(screenCenter);
        var data = new DrawData(
            TextureAssets.MagicPixel.Value,
            pos,
            new Rectangle(0, 0, 1, 1),
            color,
            rot,
            new Vector2(0.5f, 0.5f),
            new Vector2(w, h),
            SpriteEffects.None,
            0)
        {
            shader = shader
        };
        d.DrawDataCache.Add(data);
    }

    internal static void OutlinedRect(ref PlayerDrawSet d, Vector2 screenCenter, int w, int h, Color fill, Color outline, float rot = 0f)
    {
        Rect(ref d, screenCenter, w + 4, h + 4, outline, rot);
        Rect(ref d, screenCenter, w, h, fill, rot);
    }

    internal static Vector2 HeadDrawPosition(in PlayerDrawSet d)
    {
        Player p = d.drawPlayer;
        return new Vector2(
            (int)(d.Position.X - Main.screenPosition.X - p.bodyFrame.Width / 2f + p.width / 2f),
            (int)(d.Position.Y - Main.screenPosition.Y + p.height - p.bodyFrame.Height + 4f))
            + p.headPosition + d.headVect + d.helmetOffset;
    }

    internal static Vector2 BodyDrawPosition(in PlayerDrawSet d)
    {
        Player p = d.drawPlayer;
        return new Vector2(
            (int)(d.Position.X - Main.screenPosition.X - p.bodyFrame.Width / 2f + p.width / 2f),
            (int)(d.Position.Y - Main.screenPosition.Y + p.height - p.bodyFrame.Height + 4f))
            + p.bodyPosition + d.bodyVect;
    }

    internal static Color TintColor(Color baseColor, Color light) => new(
        (byte)(baseColor.R * light.R / 255),
        (byte)(baseColor.G * light.G / 255),
        (byte)(baseColor.B * light.B / 255),
        (byte)(baseColor.A * light.A / 255));

    internal static Vector2 LegsDrawPosition(in PlayerDrawSet d)
    {
        Player p = d.drawPlayer;
        return new Vector2(
            (int)(d.Position.X - Main.screenPosition.X - p.legFrame.Width / 2f + p.width / 2f),
            (int)(d.Position.Y - Main.screenPosition.Y + p.height - p.legFrame.Height + 4f))
            + p.legPosition + d.legVect;
    }

    internal static Vector2 CellPixelToScreen(in PlayerDrawSet d, Vector2 headPos, float cellX, float cellY, float width, float height)
    {
        bool flipH = (d.playerEffect & SpriteEffects.FlipHorizontally) != 0;
        bool flipV = (d.playerEffect & SpriteEffects.FlipVertically) != 0;
        float cx = flipH ? (40f - cellX - width * 0.5f) : (cellX + width * 0.5f);
        float cy = flipV ? (56f - cellY - height * 0.5f) : (cellY + height * 0.5f);
        Vector2 local = new Vector2(cx, cy) - d.headVect;
        if (d.drawPlayer.headRotation != 0f)
            local = local.RotatedBy(d.drawPlayer.headRotation);
        return headPos + local;
    }
}

// Articulated Jump Pack / Terminator Dorsal Reactor, multi-layered 2x2 flame plumes,
// cryo-vent exhaust mist, and dash afterimages. Drawn cleanly behind the player's torso.
[Autoload(Side = ModSide.Client)]
public sealed class SuitBackThrusterLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.BackAcc);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (Main.dedServ || drawInfo.headOnlyRender || drawInfo.shadow != 0f || PowerArmor.ClassicMode)
            return false;
        Player p = drawInfo.drawPlayer;
        if (p.invis || p.dead || p.ghost)
            return false;
        if (p.GetModPlayer<WalkerPilot>().Model != Order.None)
            return false;
        return p.GetModPlayer<PowerArmor>().WearingPowerArmor;
    }

    protected override void Draw(ref PlayerDrawSet d)
    {
        Player p = d.drawPlayer;
        var armor = p.GetModPlayer<PowerArmor>();
        bool heavy = armor.IsTerminator;
        int dir = p.direction;
        float grav = p.gravDir;

        // 1. Landing aftermath back pass (forked upward plumes, back impact ring, side-flung rubble).
        if (!p.mount.Active && armor.SlamImpactFlash > 0)
            SuitThrusterArt.DrawSlamImpactBack(ref d, p, armor, heavy);

        // 2. Directional dash momentum wake (crisp slipstream ribbons & tight armor silhouette echoes).
        if (!p.mount.Active)
            SuitThrusterArt.DrawDashMomentumWake(ref d, p, armor, heavy, dir, grav);

        // 3. Vertical slipstream shear lines during dive descent.
        if (!p.mount.Active && armor.DiveStage == SuitDiveStage.Descending)
            SuitThrusterArt.DrawDiveBackSlipstream(ref d, p, armor, heavy, grav);

        // During early donning (ticks 1..13), pack hasn't docked onto the spine yet.
        float packSlide = 0f;
        float packAlpha = 1f;
        if (armor.IsDonning)
        {
            if (armor.DonningTimer < 14)
                return;
            if (armor.DonningTimer < 25)
            {
                float progress = (armor.DonningTimer - 14) / 11f;
                float ease = 1f - (1f - progress) * (1f - progress);
                packSlide = (1f - ease) * 12f;
                packAlpha = MathHelper.Clamp(progress * 1.4f, 0.25f, 1f);
            }
        }

        Vector2 bodyCenter = SuitThrusterArt.BodyCenterScreen(in d);

        // Subtle mechanical thruster vibration only during high thrust (suppressed in Reduced mode).
        float jitter = !BattleEffects.Reduced && (armor.IsThrusterActive || armor.PackThrust > 0.6f) && !Main.gamePaused
            ? (((Main.GameUpdateCount / 2) % 2 == 0) ? 1f : -1f)
            : 0f;

        Vector2 packPos = SuitPixel.Snap2(bodyCenter + new Vector2(
            -dir * ((heavy ? 10f : 11f) + packSlide),
            (heavy ? -6f : -4f) * grav + jitter));

        Color light = Lighting.GetColor(p.Center.ToTileCoordinates());
        Color tint = Color.Lerp(light, Color.White, 0.14f) * packAlpha;

        // 4. Active thruster flame plumes (drawn behind pack nozzles; zero stray flames on idle/normal jump).
        if (!p.mount.Active && (armor.IsThrusterActive || armor.PackThrust > 0.28f))
            SuitThrusterArt.DrawThrusterPlumes(ref d, p, armor, packPos, heavy, dir, grav);

        // 5. Tapered cryo-vent depressurization jets from dorsal manifolds.
        if (armor.VentTimer > 0 && !p.mount.Active)
            SuitThrusterArt.DrawCryoVentPlumes(ref d, armor, packPos, heavy, dir, grav);

        // 6. Regalia carries its own docked dorsal hardware. Keep the thrusters above.
        if (RegaliaCatalog.GetVisiblePieceFaction(p, 1) < 0)
        {
            if (heavy)
                SuitThrusterArt.DrawTerminatorDorsalPack(ref d, armor, packPos, tint, dir, grav);
            else
                DrawAstartesJumpPack(ref d, armor, packPos, tint, dir, grav);
        }

        // 7. Pack lock-in flash during donning tick 23..27.
        if (armor.IsDonning && armor.DonningTimer is >= 23 and <= 27)
        {
            float f = 1f - Math.Abs(armor.DonningTimer - 24.5f) / 3f;
            Color ink = heavy ? SuitThrusterArt.InkTerminator : SuitThrusterArt.InkAstartes;
            Color flash = (heavy ? SuitThrusterArt.IonBright : SuitThrusterArt.GoldBright) * (f * BattleEffects.Flash);
            SuitPixel.Rect(ref d, packPos + new Vector2(dir * 6f, 0f), 8, 16, ink * (f * 0.72f));
            SuitPixel.Rect(ref d, packPos + new Vector2(dir * 6f, 0f), 4, 12, flash);
        }
    }

    private static void DrawAstartesJumpPack(ref PlayerDrawSet d, PowerArmor armor, Vector2 packPos, Color tint, int dir, float grav)
    {
        Texture2D tex = FieldArt.Get("Thruster");
        if (tex == null) return;

        SpriteEffects fx = SpriteEffects.None;
        if (dir < 0) fx |= SpriteEffects.FlipHorizontally;
        if (grav < 0f) fx |= SpriteEffects.FlipVertically;

        float pitch = MathHelper.Clamp(armor.PackPitch, -0.55f, 0.55f);
        var data = new DrawData(
            tex,
            packPos,
            null,
            tint,
            pitch,
            new Vector2(tex.Width * 0.5f, tex.Height * 0.5f),
            1f,
            fx,
            0)
        {
            shader = d.cBody
        };
        d.DrawDataCache.Add(data);

        // Zero persistent idle glow: ignite orange-gold turbine throat highlight ONLY during active burn.
        if (armor.IsThrusterActive || armor.PackThrust > 0.28f)
        {
            float night = SuitThrusterArt.ComputeNightFactor();
            float heat = MathHelper.Clamp(armor.PackThrust, 0.45f, 1f) * MathHelper.Lerp(0.72f, 1f, BattleEffects.Flash) * MathHelper.Lerp(1f, 0.85f, night);
            Vector2 coreAt = packPos + new Vector2(0f, 4f * grav).RotatedBy(pitch);
            SuitPixel.Rect(ref d, coreAt, 4, 4, SuitThrusterArt.JetGold * heat, pitch);
            SuitPixel.Rect(ref d, coreAt, 2, 2, SuitThrusterArt.JetCore * (heat * BattleEffects.Flash), pitch);
        }
    }
}

// High-craft Power Armor Donning Sequence (piece clamp-in, undersuit cowl, helmet lowering,
// lock flashes, front cryo vents) + Dive-Slam aerodynamic reentry shock cone.
[Autoload(Side = ModSide.Client)]
public sealed class SuitDonningLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.Head);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (Main.dedServ || drawInfo.headOnlyRender || drawInfo.shadow != 0f || PowerArmor.ClassicMode)
            return false;
        Player p = drawInfo.drawPlayer;
        if (p.invis || p.dead || p.ghost)
            return false;
        if (p.GetModPlayer<WalkerPilot>().Model != Order.None)
            return false;
        var armor = p.GetModPlayer<PowerArmor>();
        return armor.WearingPowerArmor && (armor.IsDonning || armor.IsDashing || armor.IsDiving || armor.SlamImpactFlash > 0);
    }

    protected override void Draw(ref PlayerDrawSet d)
    {
        Player p = d.drawPlayer;
        var armor = p.GetModPlayer<PowerArmor>();
        bool heavy = armor.IsTerminator;

        if (armor.IsDonning)
            DrawDonningSequence(ref d, p, armor, heavy);

        if (!p.mount.Active && armor.IsDashing)
            SuitThrusterArt.DrawDashFrontShear(ref d, p, armor, heavy, p.direction, p.gravDir);

        if (!p.mount.Active && armor.DiveStage is SuitDiveStage.Telegraph or SuitDiveStage.Descending)
            SuitThrusterArt.DrawDivePressureCone(ref d, p, armor, heavy);

        if (!p.mount.Active && armor.SlamImpactFlash > 0)
            SuitThrusterArt.DrawSlamImpactFront(ref d, p, armor, heavy);
    }

    private static void DrawDonningSequence(ref PlayerDrawSet d, Player p, PowerArmor armor, bool heavy)
    {
        int t = armor.DonningTimer;
        int dir = p.direction;
        float grav = p.gravDir;
        float flash = BattleEffects.Flash;

        Color outline = heavy ? new Color(24, 19, 30) : new Color(17, 19, 39);
        Color accent = heavy ? new Color(143, 255, 252) : new Color(255, 212, 119);
        Color steel = new Color(110, 121, 148);

        Vector2 headPos = SuitPixel.HeadDrawPosition(in d);
        Vector2 bodyPos = SuitPixel.BodyDrawPosition(in d);
        Vector2 legsPos = SuitPixel.LegsDrawPosition(in d);
        Vector2 center = new Vector2(
            d.Position.X - Main.screenPosition.X + p.width * 0.5f,
            d.Position.Y - Main.screenPosition.Y + p.height * 0.5f);

        // --- Stage 1a: Greaves clamp-in (ticks 1..12) ---
        if (t <= 9 && armor.HasVisiblePowerLegs && p.legs >= 0 && p.legs < TextureAssets.ArmorLeg.Length &&
            TextureAssets.ArmorLeg[p.legs]?.Value is Texture2D legTex)
        {
            float frac = (t - 1) / 8f;
            float ease = 1f - (1f - frac) * (1f - frac);
            float yOff = MathF.Round((1f - ease) * 6f * 0.5f) * 2f * grav;
            float clampX = MathF.Round((1f - ease) * 8f * 0.5f) * 2f;

            var legData = new DrawData(
                legTex,
                SuitPixel.Snap2(legsPos + new Vector2(0f, yOff)),
                p.legFrame,
                d.colorArmorLegs,
                p.legRotation,
                d.legVect,
                1f,
                d.playerEffect,
                0)
            {
                shader = d.cLegs
            };
            int boots = RegaliaCatalog.GetVisiblePieceFaction(p, 2);
            if (boots >= 0)
                RegaliaPlates.Legs(in d, boots, yOff * grav, clampX);
            else
                d.DrawDataCache.Add(legData);

            // Clamping knee guide brackets closing inward on 2px grid.
            Vector2 knee = center + new Vector2(0f, 12f * grav);
            SuitPixel.OutlinedRect(ref d, knee + new Vector2(-10f - clampX, 0f), 2, 6, steel, outline);
            SuitPixel.OutlinedRect(ref d, knee + new Vector2(10f + clampX, 0f), 2, 6, steel, outline);
        }
        else if (t is >= 10 and <= 13)
        {
            float a = (1f - (t - 10) / 4f) * flash;
            SuitPixel.Rect(ref d, center + new Vector2(0f, 12f * grav), 18, 2, accent * a);
        }

        // --- Stage 1b: Breastplate & Pauldrons clamshell clamp-in (ticks 6..20) ---
        if (t is >= 6 and <= 16 && armor.HasVisiblePowerBody && p.body >= 0 && p.body < TextureAssets.ArmorBody.Length &&
            TextureAssets.ArmorBody[p.body]?.Value is Texture2D bodyTex)
        {
            float frac = (t - 6) / 10f;
            float ease = 1f - (1f - frac) * (1f - frac);
            float spread = MathF.Round((1f - ease) * 8f * 0.5f) * 2f;

            // Sample real pauldron & chest plates from the player's ArmorBody composite sheet.
            Rectangle torsoCell = new(0, 0, 40, 56);
            Rectangle shoulderCell = new(0, 56, 40, 56);
            float shellAlpha = 0.85f * (1f - frac * 0.35f);

            var chestOverlay = new DrawData(
                bodyTex,
                SuitPixel.Snap2(bodyPos + new Vector2(dir * spread, 2f * grav)),
                torsoCell,
                d.colorArmorBody * shellAlpha,
                p.bodyRotation,
                d.bodyVect,
                1f,
                d.playerEffect,
                0)
            {
                shader = d.cBody
            };
            int cuirass = RegaliaCatalog.GetVisiblePieceFaction(p, 1);
            if (cuirass < 0) d.DrawDataCache.Add(chestOverlay);

            var pauldronOverlay = new DrawData(
                bodyTex,
                SuitPixel.Snap2(bodyPos + new Vector2(-dir * spread, -2f * grav)),
                shoulderCell,
                d.colorArmorBody * shellAlpha,
                p.bodyRotation,
                d.bodyVect,
                1f,
                d.playerEffect,
                0)
            {
                shader = d.cBody
            };
            if (cuirass < 0) d.DrawDataCache.Add(pauldronOverlay);

            // Clamping gothic latch bars.
            SuitPixel.Rect(ref d, center + new Vector2(-10f - spread, -2f * grav), 2, 8, accent * (0.75f * flash));
            SuitPixel.Rect(ref d, center + new Vector2(10f + spread, -2f * grav), 2, 8, accent * (0.75f * flash));
        }
        else if (t is >= 17 and <= 21)
        {
            float a = (1f - (t - 17) / 5f) * flash;
            SuitPixel.Rect(ref d, center + new Vector2(0f, -2f * grav), 22, 2, accent * a);
            SuitPixel.Rect(ref d, center + new Vector2(dir * 2f, -6f * grav), 4, 10, accent * (a * 0.7f));
        }

        // --- Stage 2: Undersuit Cowl & Helmet Lowering Seal (ticks 1..31) ---
        if (t <= 27 && armor.HasVisiblePowerHead && p.head >= 0 && p.head < TextureAssets.ArmorHead.Length)
        {
            // Armored undersuit cowl so the Marine is never headless while helmet descends.
            Vector2 cowlPos = SuitPixel.CellPixelToScreen(in d, headPos, 18f, 8f, 16f, 18f);
            SuitPixel.OutlinedRect(ref d, cowlPos, 12, 14, new Color(36, 40, 66), outline);
            SuitPixel.Rect(ref d, cowlPos + new Vector2(dir * 2f, 2f * grav), 6, 4, new Color(65, 69, 105));

            // Helmet hovers above at tick 10..14 and descends pneumatically ticks 14..27.
            if (t >= 10 && TextureAssets.ArmorHead[p.head]?.Value is Texture2D headTex)
            {
                float dropFrac = t < 14 ? 0f : (t - 14) / 13f;
                float ease = dropFrac * dropFrac * (3f - 2f * dropFrac);
                float dropY = MathF.Round((1f - ease) * 14f * 0.5f) * 2f * -grav;
                float helmAlpha = t < 14 ? (t - 9) / 5f : 1f;

                var headData = new DrawData(
                    headTex,
                    SuitPixel.Snap2(headPos + new Vector2(0f, dropY)),
                    p.bodyFrame,
                    d.colorArmorHead * helmAlpha,
                    p.headRotation,
                    d.headVect,
                    1f,
                    d.playerEffect,
                    0)
                {
                    shader = d.cHead
                };
                int helm = RegaliaCatalog.GetVisiblePieceFaction(p, 0);
                if (helm >= 0)
                    RegaliaPlates.Head(in d, helm, dropY * grav, helmAlpha);
                else
                    d.DrawDataCache.Add(headData);

                // Subtle vertical guide ticks while lowering.
                if (dropFrac < 0.92f)
                {
                    Vector2 rail = SuitPixel.CellPixelToScreen(in d, headPos, 24f, 22f, 4f, 4f);
                    SuitPixel.Rect(ref d, rail + new Vector2(-10f, dropY * 0.5f), 2, 8, steel * (0.65f * helmAlpha));
                    SuitPixel.Rect(ref d, rail + new Vector2(10f, dropY * 0.5f), 2, 8, steel * (0.65f * helmAlpha));
                }
            }
        }
        else if (t is >= 28 and <= 32)
        {
            // Airtight gorget collar lock flash!
            float a = (1f - (t - 28) / 5f) * flash;
            Vector2 collar = SuitPixel.CellPixelToScreen(in d, headPos, 18f, 26f, 18f, 2f);
            SuitPixel.Rect(ref d, collar, 20, 4, outline * (a * 0.7f));
            SuitPixel.Rect(ref d, collar, 18, 2, accent * a);
        }

        // --- Stage 4: Front Gorget Cryo-Vent Depressurization Puffs (ticks 35..52) ---
        if (t >= 35 && t <= (heavy ? 54 : 50))
        {
            float vFrac = (t - 35) / (heavy ? 19f : 15f);
            float vAlpha = MathF.Sin(vFrac * MathF.PI) * 0.85f;
            Color mist = heavy ? new Color(185, 245, 255) : new Color(214, 234, 252);
            Vector2 gorget = SuitPixel.CellPixelToScreen(in d, headPos, 24f, 24f, 8f, 4f);

            float outDist = 6f + vFrac * 16f;
            int puffW = vFrac < 0.55f ? 4 : 2;
            Vector2 p1 = gorget + new Vector2(dir * outDist, -vFrac * 4f * grav);
            SuitPixel.Rect(ref d, p1, puffW + 4, 6, outline * (vAlpha * 0.42f));
            SuitPixel.Rect(ref d, p1, puffW, 2, mist * vAlpha);
            if (!BattleEffects.Reduced)
            {
                Vector2 p2 = gorget + new Vector2(dir * (outDist * 0.65f), 4f * grav + vFrac * 4f * grav);
                SuitPixel.Rect(ref d, p2, 6, 6, outline * (vAlpha * 0.34f));
                SuitPixel.Rect(ref d, p2, 2, 2, mist * (vAlpha * 0.78f));
            }

            // Terminator Iron Halo check ring during cryo vent (dark-outlined 2x2 ticks).
            if (heavy && t <= 48)
            {
                float rFrac = (t - 35) / 13f;
                float radius = 14f + rFrac * 18f;
                float rAlpha = (1f - rFrac) * 0.88f * MathHelper.Lerp(0.7f, 1f, flash);
                int pips = BattleEffects.Reduced ? 6 : 8;
                for (int i = 0; i < pips; i++)
                {
                    float ang = MathHelper.TwoPi * i / pips + rFrac * 0.55f;
                    Vector2 pt = center + new Vector2(MathF.Cos(ang) * radius, MathF.Sin(ang) * radius * 0.68f * grav);
                    SuitPixel.Rect(ref d, pt, 6, 6, outline * (rAlpha * 0.78f));
                    SuitPixel.Rect(ref d, pt, 2, 2, SuitThrusterArt.IonCore * rAlpha);
                }
            }
        }
    }
}

// Emissive 2x2 Visor Lenses & Optical Ignition Sweep.
// Aligned directly to measured visor coordinates in AstartesHelmet_Head & TerminatorHelmet_Head.
[Autoload(Side = ModSide.Client)]
public sealed class SuitVisorLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.Head);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (Main.dedServ || drawInfo.headOnlyRender || drawInfo.shadow != 0f || PowerArmor.ClassicMode)
            return false;
        Player p = drawInfo.drawPlayer;
        if (p.invis || p.dead || p.ghost)
            return false;
        if (p.GetModPlayer<WalkerPilot>().Model != Order.None)
            return false;
        var armor = p.GetModPlayer<PowerArmor>();
        return armor.WearingPowerArmor && armor.HasVisiblePowerHead && RegaliaCatalog.GetVisiblePieceFaction(p, 0) < 0;
    }

    protected override void Draw(ref PlayerDrawSet d)
    {
        Player p = d.drawPlayer;
        var armor = p.GetModPlayer<PowerArmor>();
        bool heavy = p.head == PowerArmor.TerminatorHeadSlot;

        // Helmet is still descending during ticks 1..27; visor isn't seated yet.
        if (armor.IsDonning && armor.DonningTimer <= 27)
            return;

        Vector2 headPos = SuitPixel.HeadDrawPosition(in d);
        // Measured visor coordinates in 40x56 frame:
        // Astartes: x=26..35, y=12..13 (width 10, height 2)
        // Terminator: x=24..35, y=12..13 (width 12, height 2)
        float vx = heavy ? 24f : 26f;
        float vw = heavy ? 12f : 10f;
        Vector2 visorCenter = SuitPixel.CellPixelToScreen(in d, headPos, vx, 12f, vw, 2f);

        // Dark unlit visor beat right after helmet seals (ticks 28..30) before ignition at tick 31.
        if (armor.IsDonning && armor.DonningTimer <= 30)
        {
            Color unlit = heavy ? new Color(24, 19, 30) : new Color(17, 19, 39);
            SuitPixel.Rect(ref d, visorCenter, (int)vw, 2, unlit, p.headRotation);
            return;
        }

        Color visorBase = heavy ? new Color(35, 172, 232) : new Color(255, 81, 65);
        Color visorHot = heavy ? new Color(185, 255, 255) : new Color(255, 206, 145);

        float igniteBoost = 0f;
        if (armor.IsDonning && armor.DonningTimer >= 31 && armor.DonningTimer <= 44)
        {
            float pIgnite = (armor.DonningTimer - 31) / 13f;
            igniteBoost = MathF.Sin(pIgnite * MathF.PI);
        }

        float flare = Math.Max(igniteBoost, armor.VisorFlare);
        float flash = BattleEffects.Flash;

        // Subtle crisp emissive lenses always visible without bloom.
        SuitPixel.Rect(ref d, visorCenter, (int)vw, 2, visorBase * 0.92f, p.headRotation);
        SuitPixel.Rect(ref d, visorCenter, Math.Max(4, (int)vw - 4), 2, visorHot * (0.42f + flare * 0.48f), p.headRotation);

        // Compact optical ignition glint / short scan sweep (restrained width, never overexposed).
        if (flare > 0.16f)
        {
            float nightSoft = MathHelper.Lerp(1f, 0.84f, SuitThrusterArt.ComputeNightFactor());
            int gleamW = SuitThrusterArt.Even(vw + flare * (heavy ? 8f : 6f) * flash);
            Vector2 glintPos = visorCenter + new Vector2(p.direction * 2f, 0f).RotatedBy(p.headRotation);

            SuitPixel.Rect(ref d, glintPos, gleamW, 2, visorBase * (flare * 0.74f * flash * nightSoft), p.headRotation);
            SuitPixel.Rect(ref d, glintPos, Math.Max(4, gleamW - 4), 2, visorHot * (flare * 0.86f * flash * nightSoft), p.headRotation);
            if (!BattleEffects.Reduced && igniteBoost > 0.45f)
            {
                // Brief vertical lens cross glint at visor ignition peak only.
                SuitPixel.Rect(ref d, glintPos, 2, 4, visorHot * (igniteBoost * 0.68f * flash * nightSoft), p.headRotation);
            }
        }
    }
}
