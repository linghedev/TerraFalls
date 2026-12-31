using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

// Procedural 2x2 pixel-snapped armor and machinery primitives for the Siege Colossus.
// Emits strictly to PlayerDrawSet.DrawDataCache (zero SpriteBatch.Begin/End calls, zero heap allocations).
internal static class ColossusPlating
{
    private static readonly Rectangle UnitRect = new(0, 0, 1, 1);

    internal static float Snap2(float v) => MathF.Floor(v * 0.5f) * 2f;

    internal static Vector2 Snap2(Vector2 v) => new(Snap2(v.X), Snap2(v.Y));

    internal static float Size2(float v) => Math.Max(2f, Snap2(v + 1f));

    // Axis-aligned 2x2 pixel-snapped rectangle using top-left anchor so adjacent plates never crack or shimmer.
    internal static void Rect(List<DrawData> cache, float worldLeft, float worldTop, float w, float h, Color color)
    {
        if (w <= 0.5f || h <= 0.5f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0))
            return;
        float sw = Size2(w);
        float sh = Size2(h);
        Vector2 pos = new(Snap2(worldLeft) - Main.screenPosition.X, Snap2(worldTop) - Main.screenPosition.Y);
        cache.Add(new DrawData(TextureAssets.MagicPixel.Value, pos, UnitRect, color, 0f,
            Vector2.Zero, new Vector2(sw, sh), SpriteEffects.None, 0));
    }

    internal static void Box(List<DrawData> cache, Vector2 worldCenter, float w, float h, Color color, float rot = 0f)
    {
        if (w <= 0.5f || h <= 0.5f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0))
            return;
        float sw = Size2(w);
        float sh = Size2(h);
        if (rot == 0f)
        {
            Rect(cache, worldCenter.X - sw * 0.5f, worldCenter.Y - sh * 0.5f, sw, sh, color);
            return;
        }
        Vector2 pos = new(Snap2(worldCenter.X) - Main.screenPosition.X, Snap2(worldCenter.Y) - Main.screenPosition.Y);
        cache.Add(new DrawData(TextureAssets.MagicPixel.Value, pos, UnitRect, color, rot,
            new Vector2(0.5f, 0.5f), new Vector2(sw, sh), SpriteEffects.None, 0));
    }

    internal static void Segment(List<DrawData> cache, Vector2 from, Vector2 to, float thickness, Color color)
    {
        Vector2 delta = to - from;
        float len = delta.Length();
        if (len < 0.5f || thickness <= 0.5f || (color.A == 0 && color.R == 0 && color.G == 0 && color.B == 0))
            return;
        Vector2 pos = new(Snap2(from.X) - Main.screenPosition.X, Snap2(from.Y) - Main.screenPosition.Y);
        cache.Add(new DrawData(TextureAssets.MagicPixel.Value, pos, UnitRect, color, delta.ToRotation(),
            new Vector2(0f, 0.5f), new Vector2(len, Size2(thickness)), SpriteEffects.None, 0));
    }

    // Perpendicular vector that always points skyward / upward relative to a forward direction in either facing.
    internal static Vector2 UpPerp(Vector2 fwd, int facing)
    {
        return new Vector2(fwd.Y * facing, -fwd.X * facing);
    }

    internal static void OutlinedBar(List<DrawData> cache, Vector2 from, Vector2 to, float thickness, Color fill, Color highlight)
    {
        Segment(cache, from, to, thickness + 4f, ColossusData.Ink);
        Segment(cache, from, to, thickness, fill);
        Vector2 dir = (to - from).SafeNormalize(Vector2.UnitX);
        Vector2 perp = new(-dir.Y, dir.X);
        if (perp.Y > 0f)
            perp = -perp;
        Segment(cache, from + perp * (thickness * 0.24f), to + perp * (thickness * 0.24f), Math.Max(2f, thickness * 0.30f), highlight);
    }

    // Two-stage heavy hydraulic piston: armored cylinder housing + seal collar + gleaming inner piston rod.
    internal static void Piston(
        List<DrawData> cache,
        Vector2 from,
        Vector2 to,
        float cylWidth,
        float rodWidth,
        Color cylDark,
        Color cylMid,
        Color rodMid,
        Color rodBright,
        Color collar)
    {
        Vector2 delta = to - from;
        float len = delta.Length();
        if (len < 4f)
            return;
        Vector2 dir = delta / len;
        Vector2 up = new(-dir.Y, dir.X);
        if (up.Y > 0f)
            up = -up;

        Vector2 mid = from + dir * (len * 0.56f);

        // Exposed sliding rod from cylinder mouth to target joint.
        Segment(cache, mid - dir * 2f, to, rodWidth + 4f, ColossusData.Ink);
        Segment(cache, mid - dir * 2f, to, rodWidth, rodMid);
        Segment(cache, mid + up * (rodWidth * 0.22f), to + up * (rodWidth * 0.22f), 2f, rodBright);

        // Outer armored hydraulic cylinder sleeve.
        Segment(cache, from, mid, cylWidth + 4f, ColossusData.Ink);
        Segment(cache, from, mid, cylWidth, cylDark);
        Segment(cache, from + up * (cylWidth * 0.22f), mid + up * (cylWidth * 0.22f), Math.Max(2f, cylWidth * 0.36f), cylMid);

        // Seal collar ring at piston mouth.
        float rot = dir.ToRotation();
        Box(cache, mid, 6f, cylWidth + 6f, ColossusData.Ink, rot);
        Box(cache, mid, 2f, cylWidth + 2f, collar, rot);
    }

    // Flat 3-value plate with coherent near-black outline (for compact structural housings).
    internal static void Plate(List<DrawData> cache, Vector2 center, float w, float h, Color dark, Color mid, Color light, float rot = 0f)
    {
        Box(cache, center, w + 4f, h + 4f, ColossusData.Ink, rot);
        Box(cache, center, w, h, dark, rot);
        if (w >= 6f && h >= 6f)
        {
            Vector2 up = rot == 0f ? new Vector2(0f, -h * 0.16f) : new Vector2(MathF.Sin(rot), -MathF.Cos(rot)) * (h * 0.16f);
            Box(cache, center + up * 0.5f, w - 2f, h * 0.64f, mid, rot);
            Box(cache, center + up * 1.45f, Math.Max(2f, w - 4f), Math.Max(2f, h * 0.20f), light, rot);
        }
    }

    // Chamfered 2x2 pixel-art armor plate with 3-value cluster shading and optional gold panel edging.
    internal static void BevelPlate(
        List<DrawData> cache,
        Vector2 center,
        float w,
        float h,
        Color dark,
        Color mid,
        Color light,
        Color? topTrim = null,
        Color? bottomTrim = null,
        float cornerCut = 4f)
    {
        float sw = Size2(w);
        float sh = Size2(h);
        float cut = Snap2(Math.Min(cornerCut, Math.Max(0f, Math.Min(sw, sh) * 0.25f)));
        float left = Snap2(center.X - sw * 0.5f);
        float top = Snap2(center.Y - sh * 0.5f);

        // Coherent stepped ink outline (chamfered corners).
        Rect(cache, left - 2f, top + cut - 2f, sw + 4f, sh - cut * 2f + 4f, ColossusData.Ink);
        if (cut >= 2f)
            Rect(cache, left + cut - 2f, top - 2f, sw - cut * 2f + 4f, sh + 4f, ColossusData.Ink);

        // Base shadow cluster.
        Rect(cache, left, top + cut, sw, Math.Max(2f, sh - cut * 2f), dark);
        if (cut >= 2f)
            Rect(cache, left + cut, top, Math.Max(2f, sw - cut * 2f), sh, dark);

        // Mid armor face (upper 70% leaves crisp shadow shelf along underside).
        if (sw >= 8f && sh >= 8f)
        {
            float midH = Math.Max(2f, Snap2(sh * 0.72f));
            float sideMidH = Math.Min(midH - cut, sh - cut * 2f);
            if (sideMidH >= 2f)
                Rect(cache, left, top + cut, sw, sideMidH, mid);
            if (cut >= 2f)
                Rect(cache, left + cut, top, Math.Max(2f, sw - cut * 2f), Math.Min(midH, sh - 2f), mid);

            // Top directional highlight bevel (2px crisp edge, strict 3-value cluster).
            float litW = Math.Max(2f, sw - cut * 2f);
            Rect(cache, left + cut, top, litW, 2f, light);
            if (sh >= 14f && cut >= 2f)
                Rect(cache, left + 2f, top + cut, Math.Max(2f, sw - 4f), 2f, light);
        }

        // Optional burnished gold panel edging.
        if (topTrim.HasValue)
            Rect(cache, left + cut, top, Math.Max(2f, sw - cut * 2f), 2f, topTrim.Value);
        if (bottomTrim.HasValue && sh >= 8f)
            Rect(cache, left + cut, top + sh - 2f, Math.Max(2f, sw - cut * 2f), 2f, bottomTrim.Value);
    }

    // Recognizable stepped vaulted arch carapace armor (e.g. dorsal hood, heavy shoulder pauldron).
    // Draws coherent continuous ink outline first, then 3-value stepped tiers and gold rim edging.
    internal static void SteppedArch(
        List<DrawData> cache,
        Vector2 baseCenter,
        float baseW,
        float totalH,
        int tiers,
        Color dark,
        Color mid,
        Color light,
        Color trimDark,
        Color trimBright)
    {
        tiers = Math.Clamp(tiers, 2, 5);
        float bw = Size2(baseW);
        float th = Size2(totalH);
        float cx = Snap2(baseCenter.X);
        float bottomY = Snap2(baseCenter.Y);
        float stepH = Math.Max(4f, Snap2(th / tiers));

        // Pass 1: Unified near-black stepped silhouette.
        for (int i = 0; i < tiers; i++)
        {
            float frac = i / (float)tiers;
            float tw = Size2(bw * (1f - frac * frac * 0.58f - frac * 0.14f));
            float ty = bottomY - (i + 1) * stepH;
            float left = Snap2(cx - tw * 0.5f);
            Rect(cache, left - 2f, ty - 2f, tw + 4f, stepH + 4f, ColossusData.Ink);
        }

        // Pass 2: Layered 3-value armor tiers + stepped top highlight.
        for (int i = 0; i < tiers; i++)
        {
            float frac = i / (float)tiers;
            float tw = Size2(bw * (1f - frac * frac * 0.58f - frac * 0.14f));
            float ty = bottomY - (i + 1) * stepH;
            float left = Snap2(cx - tw * 0.5f);

            // Shadowed underside on lowest tier; solid mid body on upper arch.
            Rect(cache, left, ty, tw, stepH, i == 0 ? dark : mid);
            if (i == 0 && stepH >= 6f)
                Rect(cache, left, ty, tw, stepH - 2f, mid);

            // Crisp specular lip on exposed outer step shoulders and crown.
            Rect(cache, left, ty, tw, 2f, light);

            // Stepped seam divider between arch tiers for readable segmented plating.
            if (i > 0)
                Rect(cache, left + 4f, ty + stepH - 2f, Math.Max(2f, tw - 8f), 2f, dark);
        }

        // Pass 3: Burnished gold panel edging along lower arch brow and stepped crown rim.
        float baseLeft = Snap2(cx - bw * 0.5f);
        Rect(cache, baseLeft, bottomY - 4f, bw, 2f, trimDark);
        Rect(cache, baseLeft + 2f, bottomY - 6f, Math.Max(2f, bw - 4f), 2f, trimBright);

        float crownW = Size2(bw * (1f - ((tiers - 1f) / tiers) * ((tiers - 1f) / tiers) * 0.58f - ((tiers - 1f) / tiers) * 0.14f));
        float crownY = bottomY - tiers * stepH;
        float crownLeft = Snap2(cx - crownW * 0.5f);
        Rect(cache, crownLeft, crownY, crownW, 2f, trimBright);
    }

    // Rotated layered armor block for weapon housings, barrels, and angled thigh/greave shells.
    // Keeps skyward highlight and trim strictly on top regardless of facing (+1 or -1).
    internal static void RotArmorBlock(
        List<DrawData> cache,
        Vector2 center,
        float length,
        float height,
        float rot,
        int facing,
        Color dark,
        Color mid,
        Color light,
        Color? topTrim = null,
        Color? bottomTrim = null)
    {
        float sl = Size2(length);
        float sh = Size2(height);
        Vector2 fwd = rot.ToRotationVector2();
        Vector2 up = UpPerp(fwd, facing);

        Box(cache, center, sl + 4f, sh + 4f, ColossusData.Ink, rot);
        Box(cache, center, sl, sh, dark, rot);

        if (sh >= 6f)
        {
            Box(cache, center + up * (sh * 0.12f), Math.Max(2f, sl - 2f), Math.Max(2f, sh * 0.68f), mid, rot);
            Box(cache, center + up * (sh * 0.34f), Math.Max(2f, sl - 4f), 2f, light, rot);
        }

        if (topTrim.HasValue && sh >= 8f)
            Box(cache, center + up * (sh * 0.42f), Math.Max(2f, sl - 2f), 2f, topTrim.Value, rot);
        if (bottomTrim.HasValue && sh >= 10f)
            Box(cache, center - up * (sh * 0.42f), Math.Max(2f, sl - 4f), 2f, bottomTrim.Value, rot);
    }

    // Overlapping segmented limb armor (thighs and thick flared greaves) wrapping along from->to.
    // Front/leading face receives crimson layered plate + gold rim edging.
    internal static void SegmentedLimbArmor(
        List<DrawData> cache,
        Vector2 from,
        Vector2 to,
        float startW,
        float endW,
        int facing,
        int segments,
        Color steelDark,
        Color steelMid,
        Color steelLight,
        Color plateDark,
        Color plateMid,
        Color plateLight,
        Color trimDark,
        Color trimBright)
    {
        Vector2 delta = to - from;
        float len = delta.Length();
        if (len < 6f)
            return;

        Vector2 dir = delta / len;
        float rot = dir.ToRotation();
        // Leading (forward-facing) normal perpendicular to the limb axis.
        Vector2 front = new(-dir.Y, dir.X);
        if (front.X * facing < 0f)
            front = -front;

        // Inner armored structural core so there are zero gaps between overlapping plates.
        Segment(cache, from, to, Math.Max(8f, Math.Min(startW, endW) * 0.72f) + 4f, ColossusData.Ink);
        Segment(cache, from, to, Math.Max(8f, Math.Min(startW, endW) * 0.72f), steelDark);

        segments = Math.Clamp(segments, 2, 4);
        float segLen = len / segments;

        for (int i = 0; i < segments; i++)
        {
            float t0 = i / (float)segments;
            float t1 = (i + 1f) / segments;
            float tm = (t0 + t1) * 0.5f;
            float w = Size2(MathHelper.Lerp(startW, endW, tm));
            float sl = Size2(segLen + 4f);
            Vector2 segCenter = Vector2.Lerp(from, to, tm);

            // Outer steel greave band with crisp ink seam.
            Box(cache, segCenter, sl + 4f, w + 4f, ColossusData.Ink, rot);
            Box(cache, segCenter, sl, w, steelDark, rot);
            Box(cache, segCenter + front * (w * 0.14f), Math.Max(2f, sl - 2f), Math.Max(4f, w * 0.62f), steelMid, rot);

            // Forward-facing crimson layered armor cowl on the leading face of the greave.
            float plateW = Math.Max(4f, w * 0.46f);
            Vector2 plateCenter = segCenter + front * (w * 0.24f);
            Box(cache, plateCenter, Math.Max(4f, sl - 2f), plateW + 2f, plateDark, rot);
            Box(cache, plateCenter + front * 1.5f, Math.Max(4f, sl - 4f), Math.Max(2f, plateW * 0.72f), plateMid, rot);
            Box(cache, plateCenter + front * (plateW * 0.34f), Math.Max(2f, sl - 6f), 2f, plateLight, rot);

            // Gold trim band along the lower/distal lip of each overlapping greave segment.
            Vector2 lipPos = segCenter + dir * (segLen * 0.36f) + front * (w * 0.10f);
            Box(cache, lipPos, 4f, Math.Max(4f, w - 2f), i == segments - 1 ? trimBright : trimDark, rot);
            if (i == 0)
                Box(cache, segCenter - dir * (segLen * 0.34f) + front * (w * 0.16f), 2f, Math.Max(4f, w * 0.72f), steelLight, rot);
        }
    }

    // Crisp 2x2 stepped pixel-art venting exhaust plume (respects BattleEffects.Reduced accessibility).
    internal static void VentPlume(
        List<DrawData> cache,
        Vector2 ventOrigin,
        Vector2 driftDir,
        float intensity,
        Color hotColor,
        Color smokeColor,
        float phaseOffset)
    {
        if (intensity <= 0.05f)
            return;

        float eff = MathHelper.Clamp(intensity, 0f, 1f);
        int puffs = BattleEffects.Reduced ? 2 : (eff > 0.65f ? 4 : 3);
        Vector2 dir = driftDir.SafeNormalize(-Vector2.UnitY);
        Vector2 side = new(-dir.Y, dir.X);
        float time = Main.GameUpdateCount * 0.09f + phaseOffset;

        // Hot throat glow right at the exhaust lip.
        float throatAlpha = eff * 0.85f * BattleEffects.Flash;
        Box(cache, ventOrigin, 8f, 4f, hotColor * throatAlpha);

        for (int i = 0; i < puffs; i++)
        {
            float cycle = (time + i / (float)puffs) % 1f;
            float dist = 6f + cycle * (18f + eff * 20f);
            float sway = MathF.Sin((time + i * 1.3f) * 2.2f) * (2f + cycle * 4f);
            Vector2 p = Snap2(ventOrigin + dir * dist + side * sway);
            float sz = Size2(MathHelper.Lerp(6f, 12f + eff * 4f, cycle));
            float fade = (1f - cycle) * (0.68f * eff) * (BattleEffects.Reduced ? 0.6f : 1f);

            // Outer dark smoke silhouette puff + inner warm core near throat.
            Rect(cache, p.X - sz * 0.5f, p.Y - sz * 0.5f, sz, sz, smokeColor * fade);
            if (cycle < 0.42f)
            {
                float coreSz = Math.Max(2f, sz - 4f);
                Color inner = Color.Lerp(hotColor, Color.White, 0.35f) * (fade * (1f - cycle * 2f) * BattleEffects.Flash);
                Rect(cache, p.X - coreSz * 0.5f, p.Y - coreSz * 0.5f, coreSz, coreSz, inner);
            }
        }
    }

    internal static void Ring(List<DrawData> cache, Vector2 center, float radius, Color color, float thickness = 2f, int edges = 16, float start = 0f, float span = MathHelper.TwoPi)
    {
        Vector2 prev = center + start.ToRotationVector2() * radius;
        for (int i = 1; i <= edges; i++)
        {
            Vector2 next = center + (start + span * i / edges).ToRotationVector2() * radius;
            Segment(cache, prev, next, thickness, color);
            prev = next;
        }
    }

    internal static void GroundBrackets(List<DrawData> cache, Vector2 groundCenter, float halfW, float height, Color color)
    {
        float arm = Math.Min(22f, halfW * 0.32f);
        Vector2 bl = groundCenter + new Vector2(-halfW, -2f);
        Vector2 br = groundCenter + new Vector2(halfW, -2f);
        Segment(cache, bl, bl + new Vector2(arm, 0f), 2f, color);
        Segment(cache, bl, bl - new Vector2(0f, height), 2f, color);
        Segment(cache, bl - new Vector2(0f, height), bl + new Vector2(arm * 0.6f, -height), 2f, color * 0.78f);
        Segment(cache, br, br - new Vector2(arm, 0f), 2f, color);
        Segment(cache, br, br - new Vector2(0f, height), 2f, color);
        Segment(cache, br - new Vector2(0f, height), br - new Vector2(arm * 0.6f, height), 2f, color * 0.78f);
    }
}
