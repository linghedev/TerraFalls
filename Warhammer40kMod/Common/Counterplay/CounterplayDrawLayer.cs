using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Counterplay;

/// <summary>
/// Client-side 2x2 pixel-snapped layered arc & combat-window visuals behind the player:
/// - 8-way Vector Evade directional slipstream wake & afterimage chevrons
/// - Subtle cold-iron/gold (or Terminator cyan) back readiness halo during Riposte window
/// Zero heap allocations, zero draw calls when idle, respects BattleEffects.Reduced/Flash.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class CounterplayBackLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.BackAcc);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (Main.dedServ || drawInfo.headOnlyRender || drawInfo.shadow != 0f || !CounterplayPlayer.Enabled)
            return false;
        Player p = drawInfo.drawPlayer;
        if (p.invis || p.dead || p.ghost || p.mount.Active)
            return false;
        if (p.GetModPlayer<WalkerPilot>().Model != Order.None)
            return false;

        var cp = p.GetModPlayer<CounterplayPlayer>();
        if (!cp.WearingPowerArmor)
            return false;

        if (cp.IsEvading || cp.RiposteReady || cp.EvadeGrazedTicks > 0)
            return true;

        for (int i = 0; i < cp.EvadeAfterAlpha.Length; i++)
            if (cp.EvadeAfterAlpha[i] > 0.08f)
                return true;

        return false;
    }

    protected override void Draw(ref PlayerDrawSet d)
    {
        Player p = d.drawPlayer;
        var cp = p.GetModPlayer<CounterplayPlayer>();
        bool heavy = cp.IsTerminator;

        CounterplayArt.DrawEvadeBackWake(ref d, p, cp, heavy);
        if (cp.RiposteReady)
            CounterplayArt.DrawRiposteBackCrescent(ref d, p, cp, heavy);
    }
}

/// <summary>
/// Client-side 2x2 pixel-snapped layered arc & combat-window visuals in front of the player:
/// - Layered Precision Parry arc (dark ink -> imperial iron/gold or ion cyan -> hot crest)
///   that contracts visibly across the active parry window
/// - Fractured crimson/amber guard-break brackets during Parry whiff recovery
/// - Expanding deflection shock crescent on Parry success
/// - Compact Riposte countdown strip & diagonal execution slash arc on Riposte strike
/// - Leading directional chevron during Vector Evade & graze shimmer ring on clean evade
/// - Subtle ready glint when Parry or Evade completes cooldown
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class CounterplayFrontLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.Head);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (Main.dedServ || drawInfo.headOnlyRender || drawInfo.shadow != 0f || !CounterplayPlayer.Enabled)
            return false;
        Player p = drawInfo.drawPlayer;
        if (p.invis || p.dead || p.ghost || p.mount.Active)
            return false;
        if (p.GetModPlayer<WalkerPilot>().Model != Order.None)
            return false;

        var cp = p.GetModPlayer<CounterplayPlayer>();
        if (!cp.WearingPowerArmor)
            return false;

        return cp.ParryStage != CounterplayParryStage.None
            || cp.ParryFlashTicks > 0
            || cp.RiposteReady
            || cp.RiposteImpactTicks > 0
            || cp.IsEvading
            || cp.EvadeGrazedTicks > 0
            || cp.ParryReadyPulseTicks > 0
            || cp.EvadeReadyPulseTicks > 0;
    }

    protected override void Draw(ref PlayerDrawSet d)
    {
        Player p = d.drawPlayer;
        var cp = p.GetModPlayer<CounterplayPlayer>();
        bool heavy = cp.IsTerminator;

        if (cp.IsParryActive)
            CounterplayArt.DrawActiveParryArc(ref d, p, cp, heavy);
        else if (cp.IsParryWhiffRecovering)
            CounterplayArt.DrawWhiffGuardBreak(ref d, p, cp, heavy);

        if (cp.ParryFlashTicks > 0)
            CounterplayArt.DrawParrySuccessBurst(ref d, p, cp, heavy);

        if (cp.RiposteReady)
            CounterplayArt.DrawRiposteWindowCue(ref d, p, cp, heavy);

        if (cp.RiposteImpactTicks > 0)
            CounterplayArt.DrawRiposteImpactSlash(ref d, cp);

        if (cp.IsEvading)
            CounterplayArt.DrawEvadeLeadingWedge(ref d, p, cp, heavy);

        if (cp.EvadeGrazedTicks > 0)
            CounterplayArt.DrawEvadeGrazeRing(ref d, p, cp, heavy);

        if (cp.ParryReadyPulseTicks > 0 || cp.EvadeReadyPulseTicks > 0)
            CounterplayArt.DrawReadyGlint(ref d, p, cp, heavy);
    }
}

/// <summary>
/// Pure 2x2 pixel-grid procedural geometry for Counterplay arcs and telegraphs.
/// Keeps character silhouette and footholds clear while reading cleanly day & night.
/// </summary>
internal static class CounterplayArt
{
    private static readonly Color BreakCrimson = new(226, 68, 54);
    private static readonly Color BreakAmber = new(246, 158, 62);
    private static readonly Color SteelEdge = new(162, 180, 210);

    private static void DrawLayeredArc(
        ref PlayerDrawSet d,
        Vector2 origin,
        float radius,
        float centerAngle,
        float halfSpan,
        int segments,
        int thickness,
        Color outline,
        Color body,
        Color core,
        float alpha,
        float coreAlpha)
    {
        if (alpha <= 0.02f || segments < 2 || radius < 4f)
            return;

        float arcStep = (halfSpan * 2f) / segments;
        float chordLen = MathF.Max(4f, radius * arcStep + 2f);
        int segLen = SuitThrusterArt.Even(chordLen);
        int segThick = SuitThrusterArt.Even(thickness);

        // Pass 1: Continuous dark outer silhouette (2px border) for day/night readability.
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            float ang = centerAngle - halfSpan + halfSpan * 2f * t;
            float edgeTaper = 1f - MathF.Abs(t * 2f - 1f) * 0.45f;
            Vector2 pt = origin + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * radius;
            float tangent = ang + MathHelper.PiOver2;
            SuitThrusterArt.Rect(ref d, pt, segLen + 4, segThick + 4, outline * (alpha * edgeTaper), tangent);
        }

        // Pass 2: Saturated imperial metallic/ion body layer.
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            float ang = centerAngle - halfSpan + halfSpan * 2f * t;
            float edgeTaper = 1f - MathF.Abs(t * 2f - 1f) * 0.32f;
            Vector2 pt = origin + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * radius;
            float tangent = ang + MathHelper.PiOver2;
            SuitThrusterArt.Rect(ref d, pt, segLen, segThick, body * (alpha * edgeTaper), tangent);
        }

        // Pass 3: Restrained inner bright ridge concentrated near arc apex.
        if (coreAlpha > 0.04f)
        {
            int coreStart = Math.Max(0, segments / 4);
            int coreEnd = Math.Min(segments, segments - coreStart);
            for (int i = coreStart; i <= coreEnd; i++)
            {
                float t = i / (float)segments;
                float ang = centerAngle - halfSpan + halfSpan * 2f * t;
                Vector2 pt = origin + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * (radius - 1.5f);
                float tangent = ang + MathHelper.PiOver2;
                SuitThrusterArt.Rect(ref d, pt, Math.Max(2, segLen - 2), 2, core * coreAlpha, tangent);
            }
        }
    }

    internal static void DrawActiveParryArc(ref PlayerDrawSet d, Player p, CounterplayPlayer cp, bool heavy)
    {
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float night = SuitThrusterArt.ComputeNightFactor();

        float ratio = cp.ParryWindowRatio; // 1.0 at start -> 0.0 at expiry
        float elapsed = 1f - ratio;
        int facing = cp.ParryFacing;
        float grav = p.gravDir;

        Vector2 center = SuitThrusterArt.BodyCenterScreen(in d) + new Vector2(facing * 4f, -2f * grav);
        float centerAngle = facing >= 0 ? 0f : MathHelper.Pi;

        Color ink = heavy ? SuitThrusterArt.InkTerminator : SuitThrusterArt.InkAstartes;
        Color outerRim = heavy ? SuitThrusterArt.IonDeep : SuitThrusterArt.GoldDark;
        Color bodyCol = heavy ? SuitThrusterArt.IonBright : SuitThrusterArt.GoldBright;
        Color coreCol = heavy ? SuitThrusterArt.IonCore : SuitThrusterArt.JetCore;

        float bodyAlpha = MathHelper.Lerp(0.95f, 0.86f, night) * MathHelper.Lerp(0.75f, 1f, flash);
        float coreAlpha = MathHelper.Lerp(0.65f, 0.96f, ratio) * flash * MathHelper.Lerp(1f, 0.85f, night);

        // Outer metallic anchor arc (steady silhouette)
        float outerRadius = heavy ? 31f : 27f;
        float outerHalfSpan = MathHelper.Lerp(0.95f, 0.56f, elapsed);
        int outerSegs = reduced ? 4 : 6;
        DrawLayeredArc(ref d, center, outerRadius, centerAngle, outerHalfSpan, outerSegs, 4,
            ink, outerRim, bodyCol, bodyAlpha * 0.88f, coreAlpha * 0.65f);

        // Inner converging precision window arc: contracts cleanly toward the center crest as window expires
        float innerRadius = MathHelper.Lerp(heavy ? 24f : 21f, heavy ? 28f : 24f, elapsed);
        float innerHalfSpan = MathHelper.Lerp(0.86f, 0.18f, elapsed);
        int innerSegs = reduced ? 3 : 5;
        DrawLayeredArc(ref d, center, innerRadius, centerAngle, innerHalfSpan, innerSegs, 2,
            ink, bodyCol, coreCol, bodyAlpha, coreAlpha);

        // Crisp 2x2 apex crest & closing pincer ticks so timing reads at a single glance
        Vector2 apex = center + new Vector2(facing * outerRadius, 0f);
        SuitThrusterArt.OutlinedRect(ref d, apex, 4, 6, coreCol * coreAlpha, ink * bodyAlpha);

        for (int side = -1; side <= 1; side += 2)
        {
            float pipAng = centerAngle + side * innerHalfSpan;
            Vector2 pip = center + new Vector2(MathF.Cos(pipAng), MathF.Sin(pipAng)) * (outerRadius + 2f);
            SuitThrusterArt.OutlinedRect(ref d, pip, 2, 2, bodyCol * bodyAlpha, ink * (bodyAlpha * 0.9f));
        }
    }

    internal static void DrawWhiffGuardBreak(ref PlayerDrawSet d, Player p, CounterplayPlayer cp, bool heavy)
    {
        float ratio = cp.ParryWindowRatio; // 1.0 -> 0.0 over whiff recovery
        float drift = (1f - ratio) * 10f;
        float alpha = MathHelper.Clamp(0.35f + ratio * 0.60f, 0f, 0.92f) * MathHelper.Lerp(0.75f, 1f, BattleEffects.Flash);
        int facing = cp.ParryFacing;
        float grav = p.gravDir;

        Color ink = heavy ? SuitThrusterArt.InkTerminator : SuitThrusterArt.InkAstartes;
        Vector2 center = SuitThrusterArt.BodyCenterScreen(in d) + new Vector2(facing * 8f, -2f * grav);

        // Two fractured dark-outlined amber/crimson brackets splitting outward -> unmistakable guard-open tell
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 frag = center + new Vector2(facing * (12f + drift * 0.45f), side * (11f + drift) * grav);
            float rot = facing * side * (0.35f + (1f - ratio) * 0.35f);
            SuitThrusterArt.OutlinedRect(ref d, frag, 4, 10, BreakCrimson * alpha, ink * alpha, rot);
            SuitThrusterArt.Rect(ref d, frag, 2, 6, BreakAmber * (alpha * 0.9f), rot);
        }
    }

    internal static void DrawParrySuccessBurst(ref PlayerDrawSet d, Player p, CounterplayPlayer cp, bool heavy)
    {
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float t = 1f - cp.ParryFlashTicks / (float)Math.Max(1, cp.ParryFlashMax);
        float ease = 1f - (1f - t) * (1f - t);
        float fade = MathHelper.Clamp(1f - t * 0.95f, 0f, 1f);

        int facing = cp.ParryFacing;
        float grav = p.gravDir;
        Vector2 center = SuitThrusterArt.BodyCenterScreen(in d) + new Vector2(facing * 8f, -2f * grav);
        float centerAngle = facing >= 0 ? 0f : MathHelper.Pi;

        Color ink = heavy ? SuitThrusterArt.InkTerminator : SuitThrusterArt.InkAstartes;
        Color bodyCol = heavy ? SuitThrusterArt.IonBright : SuitThrusterArt.GoldBright;
        Color coreCol = heavy ? SuitThrusterArt.IonCore : SuitThrusterArt.JetCore;

        float radius = MathHelper.Lerp(heavy ? 24f : 20f, heavy ? 54f : 44f, ease);
        int segs = reduced ? 5 : 7;
        DrawLayeredArc(ref d, center, radius, centerAngle, 1.18f, segs, t < 0.35f ? 6 : 4,
            ink, bodyCol, coreCol, fade * MathHelper.Lerp(0.74f, 0.98f, flash), fade * flash);

        // Brief vertical deflection cross-flash at contact apex (first 5 ticks only, restrained size)
        if (t < 0.35f)
        {
            float spikeFade = (1f - t / 0.35f) * flash;
            Vector2 apex = center + new Vector2(facing * (heavy ? 26f : 22f), 0f);
            SuitThrusterArt.OutlinedRect(ref d, apex, 4, heavy ? 26 : 22, coreCol * spikeFade, ink * (spikeFade * 0.85f));
            SuitThrusterArt.OutlinedRect(ref d, apex, heavy ? 16 : 12, 4, bodyCol * spikeFade, ink * (spikeFade * 0.8f));
        }
    }

    internal static void DrawRiposteBackCrescent(ref PlayerDrawSet d, Player p, CounterplayPlayer cp, bool heavy)
    {
        bool reduced = BattleEffects.Reduced;
        float ratio = cp.RiposteWindowRatio;
        float pulse = reduced ? 0.9f : 0.78f + 0.22f * MathF.Sin(Main.GameUpdateCount * 0.24f);
        float alpha = MathHelper.Clamp(0.45f + ratio * 0.45f, 0f, 0.9f) * pulse * MathHelper.Lerp(0.75f, 1f, BattleEffects.Flash);

        Vector2 center = SuitThrusterArt.BodyCenterScreen(in d);
        Color ink = heavy ? SuitThrusterArt.InkTerminator : SuitThrusterArt.InkAstartes;
        Color col = heavy ? SuitThrusterArt.IonMid : SuitThrusterArt.GoldDark;
        Color hi = heavy ? SuitThrusterArt.IonCore : SuitThrusterArt.GoldBright;

        // Restrained back readiness arc (shrinks as riposte opportunity ticks down)
        float halfSpan = MathHelper.Lerp(0.32f, 1.25f, ratio);
        float topAngle = p.gravDir > 0f ? -MathHelper.PiOver2 : MathHelper.PiOver2;
        DrawLayeredArc(ref d, center, heavy ? 28f : 24f, topAngle, halfSpan, reduced ? 4 : 6, 2,
            ink, col, hi, alpha, alpha * 0.85f);
    }

    internal static void DrawRiposteWindowCue(ref PlayerDrawSet d, Player p, CounterplayPlayer cp, bool heavy)
    {
        float ratio = cp.RiposteWindowRatio;
        float flash = BattleEffects.Flash;
        float grav = p.gravDir;

        Color ink = heavy ? SuitThrusterArt.InkTerminator : SuitThrusterArt.InkAstartes;
        Color fill = heavy ? SuitThrusterArt.IonBright : SuitThrusterArt.GoldBright;
        Color core = heavy ? SuitThrusterArt.IonCore : SuitThrusterArt.JetCore;

        // Compact 2x2 diegetic countdown bar neatly above the helmet (zero silhouette occlusion)
        Vector2 barAnchor = SuitThrusterArt.BodyCenterScreen(in d) + new Vector2(0f, -34f * grav);
        int barW = 24;
        int fillW = Math.Max(2, SuitThrusterArt.Even(barW * ratio));
        float a = MathHelper.Lerp(0.76f, 0.98f, flash);

        SuitThrusterArt.Rect(ref d, barAnchor, barW + 4, 6, ink * (0.90f * a));
        SuitThrusterArt.Rect(ref d, barAnchor, barW, 2, SuitThrusterArt.IronDark * (0.90f * a));

        Vector2 fillCenter = barAnchor + new Vector2((fillW - barW) * 0.5f, 0f);
        SuitThrusterArt.Rect(ref d, fillCenter, fillW, 2, fill * a);
        if (fillW >= 6)
            SuitThrusterArt.Rect(ref d, fillCenter + new Vector2(fillW * 0.5f - 2f, 0f), 2, 2, core * a);
    }

    internal static void DrawRiposteImpactSlash(ref PlayerDrawSet d, CounterplayPlayer cp)
    {
        bool heavy = cp.RiposteSuit == PowerSuit.Terminator;
        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;

        float t = 1f - cp.RiposteImpactTicks / 14f;
        float ease = 1f - (1f - t) * (1f - t);
        float fade = MathHelper.Clamp(1f - t * 0.92f, 0f, 1f);

        Vector2 impactScreen = cp.RiposteImpactWorld - Main.screenPosition;
        if (impactScreen.X < -160f || impactScreen.X > Main.screenWidth + 160f
            || impactScreen.Y < -160f || impactScreen.Y > Main.screenHeight + 160f)
            return;

        Color ink = heavy ? SuitThrusterArt.InkTerminator : SuitThrusterArt.InkAstartes;
        Color outer = heavy ? SuitThrusterArt.IonMid : SuitThrusterArt.JetOrange;
        Color mid = heavy ? SuitThrusterArt.IonBright : SuitThrusterArt.GoldBright;
        Color core = heavy ? SuitThrusterArt.IonCore : SuitThrusterArt.JetCore;

        int facing = cp.RiposteImpactFacing;
        float slashAngle = facing >= 0 ? -0.58f : MathHelper.Pi + 0.58f;
        Vector2 slashDir = new(MathF.Cos(slashAngle), MathF.Sin(slashAngle));
        float length = MathHelper.Lerp(heavy ? 38f : 32f, heavy ? 84f : 68f, ease);
        Vector2 start = impactScreen - slashDir * (length * 0.5f);

        // Bold layered 2x2 diagonal imperial riposte execution slash
        SuitThrusterArt.OrientedBar(ref d, start - slashDir * 2f, slashDir, length + 4f, heavy ? 12 : 10, ink * (fade * 0.92f));
        SuitThrusterArt.OrientedBar(ref d, start, slashDir, length, heavy ? 8 : 6, outer * (fade * MathHelper.Lerp(0.76f, 1f, flash)));
        SuitThrusterArt.OrientedBar(ref d, start + slashDir * (length * 0.10f), slashDir, length * 0.80f, 4, mid * (fade * flash));
        if (t < 0.65f)
            SuitThrusterArt.OrientedBar(ref d, start + slashDir * (length * 0.20f), slashDir, length * 0.60f, 2, core * (fade * flash));

        // Secondary cross-cleave arc centered on impact
        if (!reduced)
        {
            float arcRadius = MathHelper.Lerp(14f, heavy ? 42f : 34f, ease);
            DrawLayeredArc(ref d, impactScreen, arcRadius, slashAngle + MathHelper.PiOver2, 0.85f, 5, 2,
                ink, mid, core, fade * 0.85f, fade * flash);
        }
    }

    internal static void DrawEvadeBackWake(ref PlayerDrawSet d, Player p, CounterplayPlayer cp, bool heavy)
    {
        float peakAfter = 0f;
        for (int i = 0; i < cp.EvadeAfterAlpha.Length; i++)
            if (cp.EvadeAfterAlpha[i] > peakAfter)
                peakAfter = cp.EvadeAfterAlpha[i];

        if (!cp.IsEvading && peakAfter <= 0.08f)
            return;

        bool reduced = BattleEffects.Reduced;
        float flash = BattleEffects.Flash;
        float night = SuitThrusterArt.ComputeNightFactor();

        Vector2 dir = cp.EvadeDirection.SafeNormalize(Vector2.UnitX * p.direction);
        Vector2 back = -dir;
        Vector2 perp = new(-dir.Y, dir.X);
        Vector2 center = SuitThrusterArt.BodyCenterScreen(in d);

        Color ink = heavy ? SuitThrusterArt.InkTerminator : SuitThrusterArt.InkAstartes;
        Color streakOuter = heavy ? SuitThrusterArt.IonMid : SteelEdge;
        Color streakCore = heavy ? SuitThrusterArt.IonCore : SuitThrusterArt.GoldBright;

        float intensity = cp.IsEvading ? 0.95f : MathHelper.Clamp(peakAfter * 1.1f, 0f, 0.85f);
        float bodyAlpha = intensity * MathHelper.Lerp(0.75f, 1f, flash) * MathHelper.Lerp(1f, 0.86f, night);

        // Compact silhouette echo ribs along the 8-way vector path
        int echoes = reduced ? 1 : 2;
        for (int i = Math.Min(echoes - 1, cp.EvadeAfterPos.Length - 1); i >= 0; i--)
        {
            float a = cp.EvadeAfterAlpha[i];
            if (a <= 0.10f) continue;
            Vector2 echoCenter = cp.EvadeAfterPos[i] + new Vector2(p.width * 0.5f, p.height * 0.5f) - Main.screenPosition;
            if (Vector2.DistanceSquared(echoCenter, center) > 72f * 72f)
                continue;

            float ef = a * MathHelper.Lerp(0.72f, 1f, flash);
            SuitThrusterArt.OutlinedRect(ref d, echoCenter, 4, heavy ? 22 : 18, streakOuter * ef, ink * (ef * 0.78f));
            SuitThrusterArt.Rect(ref d, echoCenter, 2, heavy ? 14 : 10, streakCore * (ef * 0.9f));
        }

        // Crisp twin directional slipstream ribbons along -EvadeDirection
        int lanes = reduced ? 2 : 3;
        float baseLen = (heavy ? 32f : 38f) * intensity;
        for (int l = 0; l < lanes; l++)
        {
            float offset = lanes == 2 ? (l == 0 ? -9f : 9f) : (l == 0 ? -12f : l == 1 ? 0f : 12f);
            float segLen = Math.Max(8f, baseLen * (l == 1 ? 1.0f : 0.72f));
            Vector2 start = center + back * 8f + perp * offset;

            SuitThrusterArt.OrientedBar(ref d, start - back * 2f, back, segLen + 4f, 6, ink * (bodyAlpha * 0.74f));
            SuitThrusterArt.OrientedBar(ref d, start, back, segLen, 2, streakOuter * bodyAlpha);
            SuitThrusterArt.OrientedBar(ref d, start, back, segLen * 0.45f, 2, streakCore * bodyAlpha);
        }
    }

    internal static void DrawEvadeLeadingWedge(ref PlayerDrawSet d, Player p, CounterplayPlayer cp, bool heavy)
    {
        float flash = BattleEffects.Flash;
        Vector2 dir = cp.EvadeDirection.SafeNormalize(Vector2.UnitX * p.direction);
        Vector2 center = SuitThrusterArt.BodyCenterScreen(in d);

        Color ink = heavy ? SuitThrusterArt.InkTerminator : SuitThrusterArt.InkAstartes;
        Color body = heavy ? SuitThrusterArt.IonBright : SuitThrusterArt.GoldBright;
        Color core = heavy ? SuitThrusterArt.IonCore : SuitThrusterArt.JetCore;

        float a = MathHelper.Lerp(0.74f, 0.96f, flash);
        DrawLayeredArc(ref d, center, heavy ? 24f : 21f, dir.ToRotation(), 0.56f, 3, 2, ink, body, core, a, a);
    }

    internal static void DrawEvadeGrazeRing(ref PlayerDrawSet d, Player p, CounterplayPlayer cp, bool heavy)
    {
        float t = 1f - cp.EvadeGrazedTicks / 14f;
        float fade = MathHelper.Clamp(1f - t, 0f, 1f);
        float flash = BattleEffects.Flash;
        Vector2 center = SuitThrusterArt.BodyCenterScreen(in d);
        Vector2 dir = cp.EvadeDirection.SafeNormalize(Vector2.UnitX * p.direction);

        Color ink = heavy ? SuitThrusterArt.InkTerminator : SuitThrusterArt.InkAstartes;
        Color body = heavy ? SuitThrusterArt.IonBright : SuitThrusterArt.GoldBright;
        Color core = heavy ? SuitThrusterArt.IonCore : SuitThrusterArt.JetCore;

        float radius = MathHelper.Lerp(18f, 36f, 1f - (1f - t) * (1f - t));
        int segs = BattleEffects.Reduced ? 4 : 6;
        DrawLayeredArc(ref d, center, radius, dir.ToRotation(), 1.35f, segs, 2, ink, body, core, fade * 0.9f, fade * flash);
    }

    internal static void DrawReadyGlint(ref PlayerDrawSet d, Player p, CounterplayPlayer cp, bool heavy)
    {
        float flash = BattleEffects.Flash;
        float grav = p.gravDir;
        Color ink = heavy ? SuitThrusterArt.InkTerminator : SuitThrusterArt.InkAstartes;
        Color col = heavy ? SuitThrusterArt.IonCore : SuitThrusterArt.GoldBright;

        if (cp.ParryReadyPulseTicks > 0)
        {
            float t = cp.ParryReadyPulseTicks / 12f;
            Vector2 pt = SuitThrusterArt.BodyCenterScreen(in d) + new Vector2(p.direction * 14f, -4f * grav);
            SuitThrusterArt.OutlinedRect(ref d, pt, 4, 8, col * (t * flash), ink * (t * 0.8f));
        }

        if (cp.EvadeReadyPulseTicks > 0)
        {
            float t = cp.EvadeReadyPulseTicks / 12f;
            Vector2 pt = SuitThrusterArt.GroundScreenPos(in d) + new Vector2(0f, -6f * grav);
            SuitThrusterArt.OutlinedRect(ref d, pt, 10, 2, col * (t * flash), ink * (t * 0.8f));
        }
    }
}
