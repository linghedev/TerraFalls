using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Client-only 2x2 logical pixel-grid renderer for Trials foes, objectives, telegraphed hazards,
/// and world-space props. Zero SpriteBatch Begin/End calls; respects Main.dedServ and BattleEffects.Reduced.
/// </summary>
internal static class TrialsArt
{
    private static int Snap2(float v) => ((int)MathF.Round(v)) & ~1;

    private static void Rect2(SpriteBatch sb, Vector2 originScreen, int lx, int ly, int lw, int lh, Color color, int dir = 1)
    {
        if (lw <= 0 || lh <= 0 || color.A == 0) return;
        int ox = Snap2(originScreen.X);
        int oy = Snap2(originScreen.Y);
        int rx = dir >= 0 ? ox + lx * 2 : ox - (lx + lw) * 2;
        int ry = oy + ly * 2;
        sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(rx, ry, lw * 2, lh * 2), color);
    }

    private static void DrawOutlineBox(SpriteBatch sb, Vector2 s, int lx, int ly, int lw, int lh, Color ink, Color fill, Color hi, int dir = 1)
    {
        Rect2(sb, s, lx - 1, ly - 1, lw + 2, lh + 2, ink, dir);
        Rect2(sb, s, lx, ly, lw, lh, fill, dir);
        if (lh >= 2) Rect2(sb, s, lx, ly, lw, 1, hi, dir);
    }

    internal static void DrawFoe(SpriteBatch sb, TrialsFoeNpc foe, Vector2 screenPos)
    {
        if (Main.dedServ) return;
        NPC n = foe.NPC;
        TrialsProfile prof = TrialsCatalog.Get(foe.Faction);
        TrialsPalette p = prof.Palette;
        int dir = n.spriteDirection == 0 ? 1 : n.spriteDirection;

        // Translucent fade during Stalker submerge/blink
        float alpha = foe.State == 4 ? 0.34f : 1f;
        float bob = MathF.Sin(Main.GameUpdateCount * 0.11f + n.whoAmI) * (TrialsFoeNpc.IsAirborne(foe.Archetype) ? 3f : 1f);
        Vector2 s = n.Center - screenPos + new Vector2(0f, bob);

        Color ink = p.Ink * alpha;
        Color dark = p.Dark * alpha;
        Color mid = p.Mid * alpha;
        Color bright = p.Bright * alpha;
        Color accent = (foe.State == 3 ? Color.Gold : p.Accent) * alpha;

        // Draw distinct silhouette per archetype (2x2 logical pixel grid)
        switch (foe.Archetype)
        {
            case TrialsFoeArchetype.Vanguard:
                DrawOutlineBox(sb, s, -7, -10, 14, 16, ink, dark, mid, dir);       // Armored torso & legs
                DrawOutlineBox(sb, s, -9, -9, 5, 6, ink, mid, bright, dir);        // Rear pauldron
                DrawOutlineBox(sb, s, 4, -9, 5, 6, ink, mid, bright, dir);         // Front pauldron
                DrawOutlineBox(sb, s, -4, -15, 8, 6, ink, mid, bright, dir);       // Helm
                Rect2(sb, s, 0, -13, 3, 2, accent, dir);                           // Visor slit
                DrawOutlineBox(sb, s, 7, -12, 3, 14, ink, bright, accent, dir);    // Raised melee blade
                break;

            case TrialsFoeArchetype.Marksman:
                DrawOutlineBox(sb, s, -6, -9, 12, 14, ink, dark, mid, dir);        // Hover torso
                DrawOutlineBox(sb, s, -3, -14, 7, 5, ink, mid, bright, dir);       // Scoped helm
                Rect2(sb, s, 1, -12, 3, 2, accent, dir);                           // Optic eye
                DrawOutlineBox(sb, s, 3, -5, 11, 3, ink, dark, bright, dir);       // Long rifle barrel
                Rect2(sb, s, 12, -5, 2, 2, accent, dir);                           // Muzzle glow
                break;

            case TrialsFoeArchetype.Aerodiver:
                // Swept twin wings
                DrawOutlineBox(sb, s, -14, -12, 9, 4, ink, dark, bright, dir);
                DrawOutlineBox(sb, s, 5, -12, 9, 4, ink, dark, bright, dir);
                Rect2(sb, s, -13, -8, 6, 2, accent * 0.85f, dir);
                Rect2(sb, s, 7, -8, 6, 2, accent * 0.85f, dir);
                DrawOutlineBox(sb, s, -5, -9, 10, 14, ink, mid, bright, dir);      // Armored body
                DrawOutlineBox(sb, s, -3, -14, 6, 5, ink, bright, Color.White * alpha, dir);
                Rect2(sb, s, 0, -12, 3, 2, accent, dir);
                break;

            case TrialsFoeArchetype.Juggernaut:
                DrawOutlineBox(sb, s, -12, -12, 24, 22, ink, dark, mid, dir);      // Heavy armored hull
                DrawOutlineBox(sb, s, -14, 5, 28, 6, ink, ink, dark, dir);         // Treads/greaves
                DrawOutlineBox(sb, s, -8, -16, 16, 6, ink, mid, bright, dir);      // Carapace dome
                Rect2(sb, s, -3, -11, 8, 2, accent, dir);                          // Twin slit visor
                DrawOutlineBox(sb, s, 9, -15, 8, 5, ink, dark, bright, dir);       // Shoulder mortar/cannon
                break;

            case TrialsFoeArchetype.Stalker:
                DrawOutlineBox(sb, s, -8, -6, 15, 10, ink, dark, mid, dir);        // Crouched frame
                DrawOutlineBox(sb, s, 1, -11, 7, 5, ink, mid, bright, dir);        // Predator crest
                Rect2(sb, s, 4, -9, 3, 2, accent, dir);                            // Gleaming eye
                // Twin hooked claws
                Rect2(sb, s, 8, -4, 6, 2, bright, dir);
                Rect2(sb, s, 9, 0, 5, 2, accent, dir);
                break;

            case TrialsFoeArchetype.Psychic:
                DrawOutlineBox(sb, s, -6, -8, 12, 17, ink, dark, mid, dir);        // Floating robe/mantle
                DrawOutlineBox(sb, s, -4, -15, 8, 7, ink, mid, bright, dir);       // Crowned helm
                Rect2(sb, s, -1, -12, 4, 2, accent, dir);                          // Astral visor
                DrawOutlineBox(sb, s, 8, -16, 2, 22, ink, bright, accent, dir);    // Conduit staff
                Rect2(sb, s, 7, -18, 4, 4, accent, dir);                           // Staff orb
                break;

            case TrialsFoeArchetype.Drone:
                DrawOutlineBox(sb, s, -8, -4, 16, 7, ink, mid, bright, dir);       // Hover disc chassis
                DrawOutlineBox(sb, s, -4, -8, 8, 4, ink, dark, bright, dir);       // Sensor dome
                Rect2(sb, s, 3, -2, 3, 2, accent, dir);                            // Markerlight lens
                Rect2(sb, s, -6, 3, 12, 2, dark, dir);                             // Thruster vent
                break;

            case TrialsFoeArchetype.ScrapRig:
                DrawOutlineBox(sb, s, -13, -7, 26, 12, ink, dark, mid, dir);       // Spiked buggy body
                DrawOutlineBox(sb, s, -11, 3, 7, 6, ink, ink, bright, dir);        // Rear wheel
                DrawOutlineBox(sb, s, 5, 3, 7, 6, ink, ink, bright, dir);          // Front wheel
                Rect2(sb, s, 12, -5, 4, 7, bright, dir);                           // Ram bumper
                // Overheating red engine block during stall!
                Color eng = foe.State == 3 ? Color.OrangeRed : accent;
                DrawOutlineBox(sb, s, -6, -12, 10, 5, ink, eng, Color.Yellow * alpha, dir);
                break;

            case TrialsFoeArchetype.Duelist:
                DrawOutlineBox(sb, s, -6, -10, 12, 18, ink, dark, mid, dir);       // Sleek armor
                DrawOutlineBox(sb, s, -4, -17, 8, 7, ink, mid, bright, dir);       // Crested helm
                Rect2(sb, s, -5, -20, 4, 4, accent, dir);                          // Plume crest
                Rect2(sb, s, 1, -14, 3, 2, Color.White * alpha, dir);              // Visor
                DrawOutlineBox(sb, s, 6, -19, 3, 24, ink, bright, accent, dir);    // Long glaive
                break;

            case TrialsFoeArchetype.TitanProxy:
                DrawOutlineBox(sb, s, -15, -18, 30, 34, ink, dark, mid, dir);      // Reactor hull
                DrawOutlineBox(sb, s, -19, -22, 10, 12, ink, mid, bright, dir);    // Left shoulder mount
                DrawOutlineBox(sb, s, 9, -22, 10, 12, ink, mid, bright, dir);      // Right shoulder mount
                DrawOutlineBox(sb, s, -6, -11, 12, 10, ink, foe.State == 3 ? Color.OrangeRed : accent, Color.White, dir); // Core
                Rect2(sb, s, -10, -25, 20, 3, accent, dir);                        // Dorsal vent bar
                break;
        }

        // Champion crown pip / Priority chevron / True Cipher subtle counter-phase glyph
        if (foe.IsChampion)
        {
            Rect2(sb, s, -5, -22, 10, 2, Color.Gold);
            Rect2(sb, s, -2, -24, 4, 2, Color.White);
        }
        else if (foe.IsPriority)
        {
            BattleEffects.Sight(n.Center - Vector2.UnitY * 32f, 10f, Color.Gold, Main.GameUpdateCount * 0.05f);
        }

        if (foe.IsTrueCipher)
        {
            // Readable counter-phase diamond marker so attentive players can distinguish the real operative
            BattleEffects.Ring(n.Center, 22f, Color.Lerp(p.Accent, Color.White, 0.45f) * 0.72f, 2f, 4, Main.GameUpdateCount * 0.05f);
        }

        // Void-Shield / Anchor-Shield halo
        if (foe.ShieldActiveNow())
        {
            float r = Math.Max(n.width, n.height) * 0.7f + 6f;
            BattleEffects.Ring(n.Center, r, Color.Cyan * 0.75f, 2.5f, 12, Main.GameUpdateCount * 0.03f);
            DrawShieldTethers(n.Center, foe.Faction, p.Accent);
        }

        // Exposed / Stalled punish ring (State == 3)
        if (foe.State == 3)
        {
            BattleEffects.Ring(n.Center, Math.Max(n.width, n.height) * 0.65f + 4f, Color.Gold * 0.85f, 2f, 16);
        }

        // Telegraph visuals (State == 1) — always crisp even at BattleEffects.Reduced!
        if (foe.State == 1)
        {
            float pulse = 0.55f + 0.45f * MathF.Sin(Main.GameUpdateCount * 0.4f);
            Color warn = Color.Lerp(p.Accent, Color.White, 0.35f) * pulse;
            Vector2 aimDir = foe.AimAngle.ToRotationVector2();
            if (foe.Archetype is TrialsFoeArchetype.Marksman or TrialsFoeArchetype.Drone or TrialsFoeArchetype.TitanProxy or TrialsFoeArchetype.Duelist)
            {
                Vector2 end = Targeting.End(n.Center, aimDir, 360f);
                BattleEffects.Line(n.Center, end, warn, 2.4f);
            }
            else if (foe.Archetype == TrialsFoeArchetype.ScrapRig)
            {
                BattleEffects.Line(n.Bottom, n.Bottom + new Vector2(dir * 240f, 0f), Color.Orange * pulse, 4f);
            }
            else if (foe.Archetype == TrialsFoeArchetype.Stalker)
            {
                // Bright silver glint star tell
                BattleEffects.Line(n.Center - new Vector2(16f, 0f), n.Center + new Vector2(16f, 0f), Color.White * pulse, 2.5f);
                BattleEffects.Line(n.Center - new Vector2(0f, 16f), n.Center + new Vector2(0f, 16f), warn, 2.5f);
            }
            else
            {
                BattleEffects.Ring(n.Center, 28f, warn, 2.5f, 12);
                BattleEffects.Line(n.Center, n.Center + aimDir * 120f, warn, 2.4f);
            }
        }
    }

    private static void DrawShieldTethers(Vector2 from, int faction, Color accent)
    {
        int objType = ModContent.NPCType<TrialsObjectiveNpc>();
        int drawn = 0;
        foreach (NPC o in Main.ActiveNPCs)
        {
            if (o.type == objType && o.ModNPC is TrialsObjectiveNpc obj && obj.Faction == faction)
            {
                BattleEffects.Line(from, o.Center, accent * 0.48f, 2f);
                if (++drawn >= 4) break;
            }
        }
    }

    internal static void DrawObjective(SpriteBatch sb, TrialsObjectiveNpc obj, Vector2 screenPos)
    {
        if (Main.dedServ) return;
        NPC n = obj.NPC;
        TrialsProfile prof = TrialsCatalog.Get(obj.Faction);
        TrialsPalette p = prof.Palette;
        float bob = MathF.Sin(Main.GameUpdateCount * 0.08f + n.whoAmI) * 2.5f;
        Vector2 s = n.Center - screenPos + new Vector2(0f, bob);

        Color core = obj.IsTrueCipher ? Color.Gold : p.Accent;
        switch (obj.Kind)
        {
            case TrialsObjKind.Conduit:
            case TrialsObjKind.Capacitor:
                DrawOutlineBox(sb, s, -6, -12, 12, 24, p.Ink, p.Dark, p.Bright);
                Rect2(sb, s, -4, -9, 8, 4, core);
                Rect2(sb, s, -4, -2, 8, 4, core);
                Rect2(sb, s, -4, 5, 8, 4, core);
                break;

            case TrialsObjKind.RuneSeal:
            case TrialsObjKind.ReanimCore:
                DrawOutlineBox(sb, s, -7, -7, 14, 14, p.Ink, p.Dark, p.Mid);
                Rect2(sb, s, -4, -4, 8, 8, core);
                Rect2(sb, s, -2, -2, 4, 4, Color.White);
                if (obj.IsTrueCipher)
                    BattleEffects.Ring(n.Center, 22f, Color.Gold * 0.9f, 2.4f, 4, Main.GameUpdateCount * 0.06f);
                break;

            case TrialsObjKind.WarpTear:
            case TrialsObjKind.RiftAnchor:
                DrawOutlineBox(sb, s, -4, -14, 8, 28, p.Ink, p.Dark, core);
                Rect2(sb, s, -2, -11, 4, 22, Color.White * 0.85f);
                break;

            case TrialsObjKind.Cyst:
            case TrialsObjKind.Synapse:
                DrawOutlineBox(sb, s, -9, -8, 18, 16, p.Ink, p.Dark, p.Mid);
                Rect2(sb, s, -5, -4, 10, 8, core);
                Rect2(sb, s, -2, -2, 4, 4, Color.White * 0.8f);
                break;

            default: // Totem, ServoNode, ForgeVent, Resonator, Spotter, Obelisk
                DrawOutlineBox(sb, s, -6, -13, 12, 26, p.Ink, p.Dark, p.Mid);
                DrawOutlineBox(sb, s, -9, 7, 18, 6, p.Ink, p.Mid, p.Bright);
                Rect2(sb, s, -3, -10, 6, 12, core);
                break;
        }

        // Countdown ring for timed objectives (Reanimation Core / Blight Cyst)
        if (obj.MaxTimer > 0)
        {
            float ratio = MathHelper.Clamp(obj.Age / (float)obj.MaxTimer, 0f, 1f);
            BattleEffects.Ring(n.Center, 26f, Color.Lerp(Color.Gold, Color.OrangeRed, ratio), 3f, 20, -MathHelper.PiOver2, ratio * MathHelper.TwoPi);
        }
        else
        {
            BattleEffects.Ring(n.Center, 22f, core * 0.55f, 1.8f, 12, Main.GameUpdateCount * 0.025f);
        }

        // Ordered Circuit (Mechanists) 1 -> 2 -> 3 indicator pips above node
        if (obj.OrderNum > 0)
        {
            int next = TrialsSystem.Instance?.LowestObjectiveOrder() ?? 1;
            Color pipColor = obj.OrderNum == next ? Color.Gold : Color.SlateGray;
            for (int i = 0; i < obj.OrderNum; i++)
            {
                int px = -((obj.OrderNum * 4) / 2) + i * 4;
                DrawOutlineBox(sb, s, px, -20, 3, 4, p.Ink, pipColor, Color.White);
            }
            if (obj.OrderNum == next)
                BattleEffects.Sight(n.Center, 24f, Color.Gold, Main.GameUpdateCount * 0.04f);
        }
    }

    internal static void DrawHazard(SpriteBatch sb, TrialsHazardProj proj)
    {
        if (Main.dedServ) return;
        Projectile p = proj.Projectile;
        TrialsProfile prof = TrialsCatalog.Get(proj.Faction);
        Color c = prof.Palette.Accent;
        Color ink = prof.Palette.Ink;
        float tWarn = MathHelper.Clamp(proj.Age / (float)proj.TelegraphTicks, 0f, 1f);
        bool armed = proj.IsArmed;

        switch (proj.Kind)
        {
            case TrialsHazardKind.Bolt:
                BattleEffects.Trail(p, c, 5f);
                BattleEffects.Beam(p.Center - p.velocity.SafeNormalize(Vector2.UnitX) * 8f,
                    p.Center + p.velocity.SafeNormalize(Vector2.UnitX) * 6f, c, 6f);
                break;

            case TrialsHazardKind.Lance:
            {
                Vector2 dir = proj.Param.ToRotationVector2();
                Vector2 end = Targeting.End(p.Center, dir, 460f);
                if (!armed)
                {
                    BattleEffects.Line(p.Center, end, c * (0.28f + 0.52f * tWarn), 2f + tWarn * 2f);
                    BattleEffects.Ring(p.Center, MathHelper.Lerp(18f, 6f, tWarn), Color.White * 0.85f, 2f, 10);
                }
                else
                {
                    BattleEffects.Line(p.Center, end, ink * 0.9f, 18f);
                    BattleEffects.Beam(p.Center, end, c, 12f);
                }
                break;
            }

            case TrialsHazardKind.ShockRing:
            {
                float maxR = Math.Clamp(proj.Param <= 10f ? 140f : proj.Param, 60f, 220f);
                if (!armed)
                {
                    BattleEffects.Ring(p.Center, maxR, c * (0.22f + 0.45f * tWarn), 2f, 24);
                    BattleEffects.Ring(p.Center, MathHelper.Lerp(maxR, 20f, tWarn), Color.White * 0.7f, 2f, 16);
                }
                else
                {
                    float progress = MathHelper.Clamp((proj.Age - proj.TelegraphTicks) / 26f, 0f, 1f);
                    float r = MathHelper.Lerp(20f, maxR, progress);
                    BattleEffects.Ring(p.Center, r, ink * 0.85f, 8f, 26);
                    BattleEffects.Ring(p.Center, r, c, 4.5f, 26);
                }
                break;
            }

            case TrialsHazardKind.MortarZone:
            {
                float r = Math.Clamp(proj.Param <= 10f ? 76f : proj.Param, 40f, 120f);
                if (!armed)
                {
                    BattleEffects.Ring(p.Center, r, c * (0.35f + 0.5f * tWarn), 2.5f, 22);
                    BattleEffects.Ring(p.Center, r * (1f - tWarn), Color.White * 0.78f, 2f, 16);
                    BattleEffects.Line(p.Center - new Vector2(8f, 0f), p.Center + new Vector2(8f, 0f), c, 2f);
                }
                else
                {
                    BattleEffects.Ring(p.Center, r, ink, 8f, 22);
                    BattleEffects.Ring(p.Center, r * 0.72f, c, 7f, 18);
                    BattleEffects.Ring(p.Center, r * 0.35f, Color.White, 5f, 12);
                }
                break;
            }

            case TrialsHazardKind.RiftSlash:
            {
                Vector2 dir = proj.Param.ToRotationVector2();
                Vector2 a = p.Center - dir * 150f;
                Vector2 b = p.Center + dir * 150f;
                if (!armed)
                {
                    BattleEffects.Line(a, b, c * (0.3f + 0.55f * tWarn), 2.5f + tWarn * 2f);
                }
                else
                {
                    BattleEffects.Line(a, b, ink, 20f);
                    BattleEffects.Beam(a, b, c, 12f);
                }
                break;
            }

            case TrialsHazardKind.MagmaGeyser:
            {
                float h = Math.Clamp(proj.Param <= 10f ? 150f : proj.Param, 80f, 200f);
                if (!armed)
                {
                    BattleEffects.Line(p.Center - new Vector2(24f, 0f), p.Center + new Vector2(24f, 0f), Color.Orange * (0.4f + 0.55f * tWarn), 4f);
                    BattleEffects.Line(p.Center, p.Center - new Vector2(0f, h * tWarn), Color.OrangeRed * 0.45f, 3f);
                }
                else
                {
                    BattleEffects.Line(p.Center, p.Center - new Vector2(0f, h), ink, 42f);
                    BattleEffects.Line(p.Center, p.Center - new Vector2(0f, h), Color.OrangeRed, 32f);
                    BattleEffects.Line(p.Center, p.Center - new Vector2(0f, h), Color.Gold, 14f);
                }
                break;
            }

            case TrialsHazardKind.MirePool:
            {
                float r = Math.Clamp(proj.Param <= 10f ? 68f : proj.Param, 36f, 110f);
                float alpha = armed ? Math.Min(1f, p.timeLeft / 18f) : 0.35f + 0.4f * tWarn;
                BattleEffects.Line(p.Center - new Vector2(r, 0f), p.Center + new Vector2(r, 0f), ink * alpha, armed ? 12f : 5f);
                BattleEffects.Line(p.Center - new Vector2(r - 4f, 0f), p.Center + new Vector2(r - 4f, 0f), c * alpha, armed ? 7f : 3f);
                break;
            }

            case TrialsHazardKind.JawLunge:
            {
                float h = Math.Clamp(proj.Param <= 10f ? 120f : proj.Param, 70f, 160f);
                if (!armed)
                {
                    // Floor ripple tell before upward shark-jaw lunge
                    BattleEffects.Line(p.Center - new Vector2(30f, 0f), p.Center + new Vector2(30f, 0f), c * (0.4f + 0.55f * tWarn), 4f);
                    BattleEffects.Ring(p.Center, 18f + tWarn * 14f, Color.White * 0.7f, 2f, 12);
                }
                else
                {
                    BattleEffects.Line(p.Center, p.Center - new Vector2(0f, h), ink, 48f);
                    BattleEffects.Line(p.Center - new Vector2(14f, 0f), p.Center - new Vector2(4f, h), c, 12f);
                    BattleEffects.Line(p.Center + new Vector2(14f, 0f), p.Center + new Vector2(4f, h), Color.White, 12f);
                }
                break;
            }

            case TrialsHazardKind.BladeOrbit:
            {
                Vector2 dir = p.rotation.ToRotationVector2();
                if (!armed)
                    BattleEffects.Line(p.Center, p.Center + dir * 180f, c * (0.28f + 0.5f * tWarn), 1.8f);
                BattleEffects.Beam(p.Center - dir * 14f, p.Center + dir * 16f, c, 6f);
                BattleEffects.Line(p.Center - dir.RotatedBy(0.5f) * 8f, p.Center + dir * 8f, Color.White, 2f);
                break;
            }
        }
    }

    internal static void DrawWorldOverlay(SpriteBatch sb, TrialsSystem sys)
    {
        TrialsProfile prof = sys.Profile;
        TrialsPalette p = prof.Palette;
        float t = Main.GameUpdateCount * 0.04f;

        // Subtle arena boundary ticks around post anchor
        BattleEffects.Ring(sys.Anchor - Vector2.UnitY * 24f, 44f, p.Accent * 0.35f, 2f, 16, t * 0.4f);

        // Draw active focus entity (Defense Core / Escort Standard or Relic Skull / Shrinking Brass Ring)
        if (sys.FocusKind == 1) // Defense Core
        {
            Vector2 s = sys.FocusPos - Main.screenPosition;
            DrawOutlineBox(sb, s, -8, -14, 16, 28, p.Ink, p.Dark, p.Bright);
            Rect2(sb, s, -5, -10, 10, 14, sys.MeterA < 35 ? Color.OrangeRed : p.Accent);
            Rect2(sb, s, -2, -7, 4, 8, Color.White);
            BattleEffects.Ring(sys.FocusPos, sys.FocusRadius, p.Accent * 0.42f, 2f, 28, t * 0.3f);
            DrawMiniBar(sys.FocusPos - Vector2.UnitY * 38f, sys.MeterA / 100f, sys.MeterA < 35 ? Color.OrangeRed : TacticalChrome.ReadyMint);
        }
        else if (sys.FocusKind == 2) // Moving Escort (Crusade Banner / Relic Servo-Skull)
        {
            Vector2 s = sys.FocusPos - Main.screenPosition + new Vector2(0f, MathF.Sin(t * 2f) * 3f);
            if (prof.Twist == TrialsTwist.CrusadeBanner)
            {
                DrawOutlineBox(sb, s, -2, -16, 4, 30, p.Ink, p.Bright, Color.White);
                DrawOutlineBox(sb, s, 2, -14, 12, 14, p.Ink, p.Dark, p.Accent);
                Rect2(sb, s, 5, -11, 6, 8, Color.White);
            }
            else
            {
                DrawOutlineBox(sb, s, -7, -7, 14, 14, p.Ink, p.Bright, Color.White);
                Rect2(sb, s, -4, -3, 3, 3, p.Accent);
                Rect2(sb, s, 1, -3, 3, 3, p.Accent);
                Rect2(sb, s, -3, 7, 6, 4, p.Mid);
            }
            BattleEffects.Ring(sys.FocusPos, sys.FocusRadius, p.Accent * 0.45f, 2f, 28, -t * 0.35f);
            DrawMiniBar(sys.FocusPos - Vector2.UnitY * 36f, sys.MeterA / 100f, sys.MeterA < 35 ? Color.OrangeRed : p.Accent);
        }
        else if (sys.FocusKind == 4) // Shrinking Brass Ring (World Eaters)
        {
            Color ringCol = sys.MeterA < 40 ? Color.OrangeRed : p.Accent;
            BattleEffects.Ring(sys.FocusPos, sys.FocusRadius, ringCol * 0.8f, 3.5f, 36, t * 0.25f);
        }

        // Draw active trial zones (Safe Pockets, Hold Boxes, Waypoints, Sacred Braziers, Flare Zones)
        for (int i = 0; i < sys.ZoneCount; i++)
        {
            TrialsZone z = sys.Zones[i];
            Color zc = z.Kind switch
            {
                TrialsZoneKind.SafePocket => Color.Cyan,
                TrialsZoneKind.HoldBox => p.Accent,
                TrialsZoneKind.Waypoint => Color.Gold,
                TrialsZoneKind.BrazierLit => Color.Gold,
                TrialsZoneKind.BrazierUnlit => i == Math.Clamp(sys.Stage - 1, 0, 2) ? Color.Orange : Color.Gray * 0.6f,
                TrialsZoneKind.FlareZone => Color.LightSkyBlue,
                _ => Color.OrangeRed
            };

            BattleEffects.Ring(z.Pos, z.Radius, zc * 0.65f, 2.5f, 24, t * 0.35f);
            if (z.Kind is TrialsZoneKind.BrazierLit or TrialsZoneKind.BrazierUnlit)
            {
                Vector2 s = z.Pos - Main.screenPosition;
                DrawOutlineBox(sb, s, -6, -4, 12, 10, p.Ink, p.Dark, p.Bright);
                if (z.Kind == TrialsZoneKind.BrazierLit || i == Math.Clamp(sys.Stage - 1, 0, 2))
                    Rect2(sb, s, -4, -10, 8, 6, z.Kind == TrialsZoneKind.BrazierLit ? Color.Gold : Color.OrangeRed);
            }
            else if (z.Kind == TrialsZoneKind.Waypoint)
            {
                BattleEffects.Sight(z.Pos, 18f, Color.Gold, t);
            }
        }
    }

    private static void DrawMiniBar(Vector2 worldPos, float ratio, Color fill)
    {
        Vector2 left = worldPos - new Vector2(26f, 0f);
        BattleEffects.Line(left - Vector2.UnitX * 2f, left + Vector2.UnitX * 54f, new Color(10, 12, 22), 8f);
        float w = 52f * MathHelper.Clamp(ratio, 0f, 1f);
        if (w > 1f) BattleEffects.Line(left, left + Vector2.UnitX * w, fill, 4f);
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class TrialsVisualSystem : ModSystem
{
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int worldIdx = layers.FindIndex(l => l.Name == "Vanilla: Entity Health Bars");
        if (worldIdx >= 0)
        {
            layers.Insert(worldIdx, new LegacyGameInterfaceLayer(
                "Warhammer40kMod: Trials World",
                DrawWorldLayer,
                InterfaceScaleType.Game));
        }

        int uiIdx = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (uiIdx >= 0)
        {
            layers.Insert(uiIdx, new LegacyGameInterfaceLayer(
                "Warhammer40kMod: Trials HUD",
                DrawHudLayer,
                InterfaceScaleType.UI));
        }
    }

    private static bool DrawWorldLayer()
    {
        var sys = TrialsSystem.Instance;
        if (Main.dedServ || Main.gameMenu || sys == null || !sys.Active) return true;
        if (Main.LocalPlayer.DistanceSQ(sys.Anchor) > 1800f * 1800f) return true;
        TrialsArt.DrawWorldOverlay(Main.spriteBatch, sys);
        return true;
    }

    private static bool DrawHudLayer()
    {
        var sys = TrialsSystem.Instance;
        if (Main.dedServ || Main.gameMenu || Main.hideUI || Main.mapFullscreen || Main.ingameOptionsWindow
            || sys == null || !sys.Active) return true;
        if (ModContent.GetInstance<ManualSystem>()?.Open == true
            || ModContent.GetInstance<DebugPanelSystem>()?.Open == true
            || ModContent.GetInstance<DoctrineUISystem>()?.Open == true) return true;

        Player p = Main.LocalPlayer;
        if (p.DistanceSQ(sys.Anchor) > 2200f * 2200f) return true;

        int sw = Main.screenWidth;
        int sh = Main.screenHeight;
        if (sw < 420 || sh < 300) return true;

        TrialsProfile prof = sys.Profile;
        bool outside = !sys.IsParticipantInRange(p) && !sys.Ending;
        bool banner = !outside && (sys.Phase == TrialsPhase.Prep || sys.Ending);

        int width = banner ? Math.Min(400, sw - 60) : Math.Clamp(sw / 4, 248, 326);
        int height = banner ? 70 : 66;
        int x = banner ? (sw - width) / 2 : 16;
        int y = banner ? (int)(sh * 0.22f) : BattleControls.Top(sh);

        Color accent = outside
            ? TacticalChrome.AlertCrimson
            : sys.Phase == TrialsPhase.Victory
                ? Color.Gold
                : prof.Palette.Accent;

        SpriteBatch sb = Main.spriteBatch;
        TacticalChrome.ChamferedFrame(sb, new Rectangle(x, y, width, height), accent);

        int left = x + 14;
        int inner = width - 28;
        string title = Words.Text("Ascension.Trials.Name." + prof.Key);
        if (sys.PracticeRun) title = Words.Text("Ascension.Trials.PracticeTag") + " " + title;
        else if (sys.Tainted) title = Words.Text("Ascension.Trials.TaintedTag") + " " + title;

        string status = outside
            ? Words.Text("Ascension.Trials.HudReturn",
                p.Center.X < sys.Anchor.X ? ">" : "<",
                (int)MathF.Ceiling(p.Distance(sys.Anchor) / 16f),
                Math.Max(0, TrialsSystem.WithdrawalLimit - sys.AwayTicks + 59) / 60)
            : sys.ObjectiveLine();

        if (banner)
        {
            TacticalChrome.FittedText(sb, title, new Vector2(x + width * 0.5f, y + 22),
                TacticalChrome.GoldText, inner, 22, 0.98f, 0.52f, 0.5f);
            TacticalChrome.FittedText(sb, status, new Vector2(x + width * 0.5f, y + 48),
                accent, inner, 18, 0.84f, 0.5f, 0.5f);
            return true;
        }

        int remSec = Math.Max(0, sys.TimeLimit - sys.TotalTick + 59) / 60;
        string head = Words.Text("Ascension.Trials.HudStage", title, Math.Clamp(sys.Stage, 1, 3));
        TacticalChrome.FittedText(sb, head, new Vector2(left, y + 17), TacticalChrome.GoldText, inner - 52, 17, 0.82f);
        TacticalChrome.FittedText(sb, $"{remSec / 60}:{remSec % 60:00}", new Vector2(x + width - 14, y + 17),
            remSec <= 15 ? Color.Salmon : TacticalChrome.Parchment, 48, 16, 0.74f, 0.44f, 1f);

        TacticalChrome.FittedText(sb, status, new Vector2(left, y + 37), accent, inner, 16, 0.76f);

        // Contextual primary gauge bar
        float barRatio;
        Color barColor = accent;
        if (prof.Mode == TrialsMode.BastionDefend)
        {
            barRatio = sys.MeterA / 100f;
            barColor = sys.MeterA < 35 ? Color.OrangeRed : TacticalChrome.ReadyMint;
        }
        else if (prof.Mode == TrialsMode.MovingEscort)
        {
            barRatio = sys.MeterB / 100f;
            barColor = sys.MeterA < 35 ? Color.OrangeRed : accent;
        }
        else if (prof.Twist is TrialsTwist.RitualRace or TrialsTwist.BlackoutFlare or TrialsTwist.SpeartipOfficer)
        {
            barRatio = sys.MeterB / 100f;
            barColor = sys.MeterB > 65 ? Color.OrangeRed : Color.Gold;
        }
        else if (prof.Twist is TrialsTwist.SacredBraziers or TrialsTwist.CodexOrders or TrialsTwist.ShrinkingRing)
        {
            barRatio = sys.MeterA / 100f;
        }
        else
        {
            barRatio = Math.Clamp(sys.Stage / 3f, 0.08f, 1f);
        }

        TacticalChrome.GaugeBar(sb, new Rectangle(left, y + 48, inner, 8), barRatio, barColor);
        return true;
    }
}
