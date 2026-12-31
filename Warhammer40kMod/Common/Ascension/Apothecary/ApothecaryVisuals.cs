using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Players;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Client-only 2x2 pixel-snapped player augmentation tells:
/// - Implant Tier 3 (active): hovering copper-teal Servo-Skull Auspex behind shoulder
/// - Psy (active): subtle orbiting violet-gold astral rune pip (2 at Tier 2, 3 at Tier 3)
/// - Primed Executioner / Counter Follow-Through: warm crimson-gold wrist glint
/// - Active Skill cast flash: clean expanding dark-outlined pixel chevron burst
/// Zero allocations, zero draw calls when tracks are dormant, respects BattleEffects.Reduced/Flash.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class ApothecaryPlayerLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.Head);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (Main.dedServ || drawInfo.headOnlyRender || drawInfo.shadow != 0f)
            return false;
        Player p = drawInfo.drawPlayer;
        if (p.invis || p.dead || p.ghost)
            return false;

        var ap = p.GetModPlayer<ApothecaryPlayer>();
        if (!ap.HasAnyTrack)
            return false;

        bool hasServo = ap.GetTier(ApothecaryTrack.Implant) >= 3 && ap.GetMode(ApothecaryTrack.Implant) > 0;
        bool hasPsy = ap.GetTier(ApothecaryTrack.Psy) > 0 && ap.GetMode(ApothecaryTrack.Psy) > 0;
        bool hasMeleeGlint = (ap.PrimedExecutionReady || ap.CounterFollowReady) && ap.GetMode(ApothecaryTrack.Melee) > 0;
        bool hasFlash = ap.CastFlashTicks > 0;
        return hasServo || hasPsy || hasMeleeGlint || hasFlash;
    }

    protected override void Draw(ref PlayerDrawSet d)
    {
        Player p = d.drawPlayer;
        var ap = p.GetModPlayer<ApothecaryPlayer>();
        float time = (Main.GameUpdateCount % 100000) * 0.06f;
        float flash = BattleEffects.Flash;
        Vector2 center = SuitThrusterArt.BodyCenterScreen(in d);
        int dir = p.direction;
        float grav = p.gravDir;

        // 1. Implant Tier 3: Hovering Servo-Skull Auspex behind upper shoulder
        if (ap.GetTier(ApothecaryTrack.Implant) >= 3 && ap.GetMode(ApothecaryTrack.Implant) > 0
            && p.GetModPlayer<WalkerPilot>().Model == Order.None)
        {
            float bob = MathF.Sin(time * 1.4f) * 3f;
            Vector2 skull = center + new Vector2(-dir * 20f, (-18f + bob) * grav);
            Color ink = ApothecaryCatalog.InkDark;
            Color bone = new(218, 206, 174);
            Color lens = ap.GetMode(ApothecaryTrack.Implant) == 2 ? ApothecaryCatalog.GoldHot : ApothecaryCatalog.ImplantTint;
            SuitThrusterArt.OutlinedRect(ref d, skull, 8, 8, bone, ink);
            SuitThrusterArt.Rect(ref d, skull + new Vector2(dir * 2f, 0f), 4, 4, lens * flash);
            // Tiny trailing cable pip
            SuitThrusterArt.Rect(ref d, skull + new Vector2(-dir * 2f, 6f * grav), 2, 4, ink);
        }

        // 2. Psychic Discipline active: restrained orbiting astral rune motes
        int psyTier = ap.GetTier(ApothecaryTrack.Psy);
        int psyMode = ap.GetMode(ApothecaryTrack.Psy);
        if (psyTier > 0 && psyMode > 0 && !BattleEffects.Reduced)
        {
            Color runeColor = psyMode switch
            {
                1 => ApothecaryCatalog.ImplantTint,
                2 => ApothecaryCatalog.GoldHot,
                _ => ApothecaryCatalog.PsyTint
            };
            int pips = Math.Clamp(psyTier, 1, 3);
            for (int i = 0; i < pips; i++)
            {
                float a = time * 0.85f + i * (MathHelper.TwoPi / pips);
                Vector2 orb = center + new Vector2(MathF.Cos(a) * 24f, MathF.Sin(a) * 8f - 10f * grav);
                SuitThrusterArt.OutlinedRect(ref d, orb, 4, 4, runeColor * (0.85f * flash), ApothecaryCatalog.InkDark * 0.85f);
            }
        }

        // 3. Melee Primed Execution / Counter Follow-Through wrist glint
        if ((ap.PrimedExecutionReady || ap.CounterFollowReady) && ap.GetMode(ApothecaryTrack.Melee) > 0)
        {
            Vector2 wrist = center + new Vector2(dir * 12f, 2f * grav);
            Color glint = ap.PrimedExecutionReady ? ApothecaryCatalog.GoldHot : ApothecaryCatalog.MeleeTint;
            SuitThrusterArt.OutlinedRect(ref d, wrist, 6, 4, glint * flash, ApothecaryCatalog.InkDark * 0.9f);
        }

        // 4. Active Skill Cast Flash pulse
        if (ap.CastFlashTicks > 0)
        {
            float prog = 1f - ap.CastFlashTicks / 18f;
            float alpha = (1f - prog) * flash;
            Color tint = ApothecaryCatalog.TrackColor(ap.CastFlashTrack);
            float spread = MathHelper.Lerp(10f, 30f, prog);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 wing = center + new Vector2(side * spread, -4f * grav);
                SuitThrusterArt.OutlinedRect(ref d, wing, 4, 14, tint * alpha, ApothecaryCatalog.InkDark * (alpha * 0.85f));
            }
        }
    }
}
