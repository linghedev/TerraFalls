using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Warhammer40kMod.Common.Players;

namespace Warhammer40kMod.Common.Ascension;

// The atlas is 34 rows of ten native player layers. Slots are read independently,
// so a social helm, a different cuirass and a third pair of boots can all be worn.
internal static class RegaliaPlates
{
    internal enum Part { Pack, FarLeg, NearLeg, Torso, Helm, Shoulder, Forearm, Optics, FarArm, Hip }
    const int Width = 48, Height = 56;

    private static void Queue(in PlayerDrawSet d, int faction, Part part, Vector2 anchor, Vector2 pivot,
        float rotation, Color light, int dye, float x, float y, float bend = 0f)
    {
        if (faction < 0 || light.A == 0) return;
        // Player layers have a 40x56 pivot. Our painted sheets contain four extra pixels
        // on each side for pauldrons and a two-pixel gutter under the boot soles.
        bool h = (d.playerEffect & SpriteEffects.FlipHorizontally) != 0;
        bool v = (d.playerEffect & SpriteEffects.FlipVertically) != 0;
        Vector2 at = new(20f + (h ? -x : x), v ? 30f - y : 26f + y);
        Vector2 origin = new(24, 28);
        if (bend != 0f)
        {
            // Pivot around the elbow inside the shoulder cap instead of orbiting the torso.
            Vector2 elbow = new(part == Part.Forearm ? -8 : 10, -4);
            if (h) elbow.X *= -1;
            if (v) elbow.Y *= -1;
            at += elbow;
            origin += elbow;
            if (h != v) bend *= -1;
        }
        Vector2 pos = anchor + (at - pivot).RotatedBy(rotation);
        var src = new Rectangle((int)part * Width, faction * Height, Width, Height);
        d.DrawDataCache.Add(new DrawData(ArmorySprites.Wear, pos, src, light,
            rotation + bend, origin, 1f, d.playerEffect, 0) { shader = dye });
    }

    private static void Shell(in PlayerDrawSet d, int id, Part part, float x = 0, float y = 0, float bend = 0f)
    {
        Queue(in d, id, part, RegaliaDraw.BodyAnchor(in d), d.bodyVect, d.drawPlayer.bodyRotation,
            d.colorArmorBody, d.cBody, x, y + RegaliaDraw.GetWalkBobCellY(d.drawPlayer), bend);
    }

    // The pack docks in the same 14..25 tick interval as the original power suit.
    internal static void Back(in PlayerDrawSet d, int id)
    {
        Player p = d.drawPlayer;
        var armor = p.GetModPlayer<PowerArmor>();
        float offset = 0f;
        if (armor.IsDonning && armor.DonningTimer < 25)
        {
            if (armor.DonningTimer < 14) return;
            float remaining = (25f - armor.DonningTimer) / 11f;
            offset = -2f * MathF.Round(6f * remaining * remaining);
        }
        else if (MathF.Abs(p.velocity.X) > 2f)
            offset = MathHelper.Clamp(2f * MathF.Round(RegaliaDraw.GetSway(p) * .18f), -2f, 2f);
        Shell(in d, id, Part.Pack, offset);
    }

    internal static void Legs(in PlayerDrawSet d, int id, float drop = 0f, float spread = 0f)
    {
        Player p = d.drawPlayer;
        Vector2 anchor = RegaliaDraw.LegsAnchor(in d);
        RegaliaLegPose pose = RegaliaDraw.GetLegPose(p);
        // Feet are pinned on grounded frames. Blend knee translation for the passing pose.
        float x0 = 2f * MathF.Round((pose.BackBootX - 10 + pose.BackKneeX - 12) * .25f);
        float x1 = 2f * MathF.Round((pose.FrontBootX - 26 + pose.FrontKneeX - 26) * .25f);
        float y0 = pose.BackBootY - 46, y1 = pose.FrontBootY - 46;
        if (p.sitting.isSitting)
        {
            x0 = 4; x1 = 6; y0 = y1 = -4;
        }
        // A narrow overlap cut from the original waist maintains a solid hip as the boots part.
        Queue(in d, id, Part.Hip, anchor, d.legVect, p.legRotation, d.colorArmorLegs,
            d.cLegs, 0, drop + RegaliaDraw.GetWalkBobCellY(p));
        Queue(in d, id, Part.FarLeg, anchor, d.legVect, p.legRotation, d.colorArmorLegs,
            d.cLegs, x0 - spread, y0 + drop);
        Queue(in d, id, Part.NearLeg, anchor, d.legVect, p.legRotation, d.colorArmorLegs,
            d.cLegs, x1 + spread, y1 + drop);
    }

    private static float Lift(Player p)
    {
        // Rotate just the forearms. The weapon itself keeps the game's normal held-item transform.
        if (p.itemAnimation <= 0 || p.HeldItem.IsAir) return 0f;
        float aim = (p.itemRotation.ToRotationVector2() * p.direction).Y * p.gravDir;
        return -.96f + aim * .54f;
    }

    internal static void Body(in PlayerDrawSet d, int id)
    {
        float lift = Lift(d.drawPlayer);
        Shell(in d, id, Part.FarArm, bend: lift * .8f);
        Shell(in d, id, Part.Torso);
    }

    internal static void Shoulder(in PlayerDrawSet d, int id)
    {
        Player p = d.drawPlayer;
        float lift = Lift(p);
        float swing = 0f;
        if (lift == 0f && MathF.Abs(p.velocity.X) > .2f)
            swing = Math.Clamp(RegaliaDraw.GetLegPose(p).BackKneeX - 12f, -2f, 2f);
        Shell(in d, id, Part.Forearm, swing, bend: lift);
        Shell(in d, id, Part.Shoulder);
    }

    internal static void Head(in PlayerDrawSet d, int id, float y = 0f, float opacity = 1f)
    {
        Player p = d.drawPlayer;
        var armor = p.GetModPlayer<PowerArmor>();
        Vector2 anchor = RegaliaDraw.HeadAnchor(in d);
        y += RegaliaDraw.GetWalkBobCellY(p);
        Queue(in d, id, Part.Helm, anchor, d.headVect, p.headRotation,
            d.colorArmorHead * opacity, d.cHead, 0, y);
        bool dark = armor.IsDonning && armor.DonningTimer <= 30;
        float flare = armor.VisorFlare;
        if (armor.IsDonning && armor.DonningTimer is >= 31 and <= 44)
            flare = MathF.Max(flare, MathF.Sin((armor.DonningTimer - 31) / 13f * MathF.PI));
        Color lens = dark ? new Color(34, 29, 51) :
            RegaliaDraw.Emissive(Color.White, d.colorArmorHead, .74f + .26f * flare);
        Queue(in d, id, Part.Optics, anchor, d.headVect, p.headRotation,
            lens * opacity, 0, 0, y);
    }

    // Regalia reuses the existing equip IDs for gameplay. Remove only the shared base artwork
    // and only after the replacement slot has supplied its draw data. Never hide skin, wings,
    // weapons, dyes, vanilla pieces in a mixed set or the original Astartes set.
    internal static void RemoveBacking(in PlayerDrawSet d)
    {
        var p = d.drawPlayer;
        if (p == null || d.DrawDataCache == null || !RegaliaDraw.ShouldDrawBase(in d)) return;
        bool helm = p.head == RegaliaSlots.Head && p.head > 0;
        bool chest = p.body == RegaliaSlots.Body && p.body > 0;
        bool boots = p.legs == RegaliaSlots.Legs && p.legs > 0;
        if (!helm && !chest && !boots) return;
        var atlas = ArmorySprites.LoadedWear;
        if (atlas == null) return;
        Texture2D head = null, body = null, legs = null;
        var cache = d.DrawDataCache;
        foreach (var entry in cache)
        {
            if (entry.texture != atlas || entry.sourceRect is not Rectangle rect) continue;
            switch ((Part)(rect.X / Width))
            {
                case Part.Helm when helm: head = ArmorySprites.BaseArt(0); break;
                case Part.Torso when chest: body = ArmorySprites.BaseArt(1); break;
                case Part.NearLeg when boots: legs = ArmorySprites.BaseArt(2); break;
            }
        }
        if (head == null && body == null && legs == null) return;
        for (int j = cache.Count - 1; j >= 0; j--)
        {
            var tex = cache[j].texture;
            if (tex != null && (tex == head || tex == body || tex == legs))
                cache.RemoveAt(j);
        }
    }
}
