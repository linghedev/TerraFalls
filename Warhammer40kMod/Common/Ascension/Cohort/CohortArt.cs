using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Procedural 2x2 logical-pixel art library for Module Cohort (SealWeapon70..81).
/// Strictly follows bold dark silhouette, 3-value clusters, limited palette + one hot accent,
/// readable poses under ReduceFlashes, zero SpriteBatch Begin/End calls, and Main.dedServ safety.
/// </summary>
internal static class CohortArt
{
    internal static readonly Color Ink = new(18, 16, 28);
    internal static readonly Color SlateDark = new(44, 48, 62);
    internal static readonly Color SlateMid = new(92, 102, 122);
    internal static readonly Color SlateLight = new(184, 198, 218);

    // 12 cohesive limited palettes: (Dark, Mid, Highlight, HotAccent)
    private static readonly (Color Dark, Color Mid, Color Light, Color Accent)[] Palettes =
    [
        // 0: 70 Iron Servitor-Skull (Iron + Brass + Amber Optic)
        (new Color(52, 54, 64), new Color(138, 114, 74), new Color(216, 194, 138), new Color(255, 196, 62)),
        // 1: 71 Brass Tarantula Tripod (Iron + Riveted Brass + Crimson Sight)
        (new Color(48, 44, 42), new Color(156, 116, 54), new Color(224, 186, 108), new Color(248, 84, 62)),
        // 2: 72 Chitin Ripper-Mite (Violet Chitin + Bone + Chartreuse Venom)
        (new Color(62, 28, 76), new Color(122, 56, 138), new Color(222, 206, 168), new Color(198, 248, 88)),
        // 3: 73 Azure Shield-Drone (Cobalt + Slate-White + Cyan Hardlight)
        (new Color(32, 66, 118), new Color(76, 134, 198), new Color(212, 228, 244), new Color(78, 238, 255)),
        // 4: 74 Sanctum Brazier Pylon (Wrought Iron + Gold + Sacred Flame)
        (new Color(46, 38, 48), new Color(148, 104, 46), new Color(238, 196, 102), new Color(255, 116, 46)),
        // 5: 75 Emerald Scarab Construct (Obsidian + Jade-Bronze + Gauss Emerald)
        (new Color(26, 46, 44), new Color(56, 118, 92), new Color(172, 196, 146), new Color(72, 255, 136)),
        // 6: 76 Scrap Deff-Kopter (Rust Red + Hazard Yellow + Hot Exhaust Orange)
        (new Color(98, 34, 28), new Color(176, 64, 42), new Color(232, 192, 68), new Color(255, 132, 38)),
        // 7: 77 Vox-Wing Interceptor (Azure + Gilded Trim + Crimson Markerlight)
        (new Color(30, 62, 108), new Color(68, 128, 194), new Color(236, 204, 118), new Color(255, 72, 88)),
        // 8: 78 Arc-Coil Tesla Spire (Copper + Ceramic + Voltaic Turquoise)
        (new Color(74, 44, 34), new Color(168, 96, 58), new Color(216, 222, 230), new Color(84, 244, 255)),
        // 9: 79 Warp-Glass Familiar (Void Violet + Gilded Astrolabe + Prism Cyan)
        (new Color(58, 24, 104), new Color(128, 66, 208), new Color(238, 198, 94), new Color(104, 242, 255)),
        // 10: 80 Automaton Siege-Strider (Gunmetal + War Bronze + Crimson Visor)
        (new Color(44, 48, 58), new Color(124, 96, 62), new Color(196, 208, 224), new Color(255, 92, 54)),
        // 11: 81 Aurelian Relay Monolith (Obsidian + Sovereign Gold + Solar White-Gold)
        (new Color(42, 34, 46), new Color(188, 138, 42), new Color(248, 218, 118), new Color(255, 248, 196)),
        // 12: CohortWardBuff (Azure Aegis Ward)
        (new Color(28, 62, 116), new Color(64, 152, 226), new Color(212, 242, 255), new Color(96, 248, 255)),
    ];

    internal static Color DarkFor(int index) => Palettes[Math.Clamp(index, 0, Palettes.Length - 1)].Dark;
    internal static Color PrimaryFor(int index) => Palettes[Math.Clamp(index, 0, Palettes.Length - 1)].Mid;
    internal static Color LightFor(int index) => Palettes[Math.Clamp(index, 0, Palettes.Length - 1)].Light;
    internal static Color AccentFor(int index) => Palettes[Math.Clamp(index, 0, Palettes.Length - 1)].Accent;

    // =========================================================================
    // 1. UI Helpers (Inventory Weapon Icons & Buff Bar Emblems)
    // =========================================================================

    internal static Vector2 InventoryCenter(Vector2 position, Rectangle frame, Vector2 origin, float scale) =>
        position + (frame.Size() * 0.5f - origin) * scale;

    private static Color Mul(Color a, Color b) => new(
        (byte)(a.R * b.R / 255),
        (byte)(a.G * b.G / 255),
        (byte)(a.B * b.B / 255),
        (byte)(a.A * b.A / 255)
    );

    private static void UiBox(SpriteBatch sb, Vector2 center, float w, float h, float rot, Color color)
    {
        if (color.A == 0 || w <= 0f || h <= 0f) return;
        sb.Draw(
            TextureAssets.MagicPixel.Value,
            center,
            new Rectangle(0, 0, 1, 1),
            color,
            rot,
            new Vector2(0.5f, 0.5f),
            new Vector2(MathF.Max(1f, w), MathF.Max(1f, h)),
            SpriteEffects.None,
            0f
        );
    }

    private static void UiSeg(SpriteBatch sb, Vector2 a, Vector2 b, float thick, Color color)
    {
        Vector2 d = b - a;
        float len = d.Length();
        if (len < 0.5f || thick <= 0f || color.A == 0) return;
        sb.Draw(
            TextureAssets.MagicPixel.Value,
            a,
            new Rectangle(0, 0, 1, 1),
            color,
            d.ToRotation(),
            new Vector2(0f, 0.5f),
            new Vector2(len, MathF.Max(1f, thick)),
            SpriteEffects.None,
            0f
        );
    }

    internal static void DrawWeaponIcon(SpriteBatch sb, int idx, Vector2 center, Color tint, float rot, float scale)
    {
        ArmorySprites.Icon(sb, 70 + idx, center, tint, rot, scale * .83f);
    }

    internal static void DrawBuffEmblem(SpriteBatch sb, int idx, Vector2 topLeft, Color drawColor)
    {
        if (Main.dedServ) return;
        Vector2 c = topLeft + new Vector2(16f, 16f);
        Color ink = Mul(drawColor, Ink);
        Color dk = Mul(drawColor, DarkFor(idx));
        Color md = Mul(drawColor, PrimaryFor(idx));
        Color lt = Mul(drawColor, LightFor(idx));
        Color ac = Mul(drawColor, AccentFor(idx));

        // 32x32 bordered gothic badge
        UiBox(sb, c, 30f, 30f, 0f, ink);
        UiBox(sb, c, 26f, 26f, 0f, dk);
        UiBox(sb, c + new Vector2(0f, -11f), 22f, 2f, 0f, md);
        UiBox(sb, c + new Vector2(0f, 11f), 22f, 2f, 0f, md);

        if (idx == 12)
        {
            // CohortWardBuff: Azure interlocking shield emblem
            UiBox(sb, c, 16f, 18f, 0f, ink);
            UiBox(sb, c, 12f, 14f, 0f, md);
            UiBox(sb, c, 8f, 10f, 0f, lt);
            UiBox(sb, c, 4f, 12f, 0f, ac);
            UiBox(sb, c, 10f, 4f, 0f, ac);
            return;
        }

        // Miniature weapon/unit icon centered inside the badge
        DrawWeaponIcon(sb, idx, c, drawColor, 0f, 0.78f);
    }

    // =========================================================================
    // 2. Individualized Animated Unit Silhouettes (Units 70..81)
    // =========================================================================

    private static Color Lit(Color baseCol, Color lightColor, float emissive = 0f)
    {
        Color lit = Mul(baseCol, lightColor);
        return emissive > 0f ? Color.Lerp(lit, baseCol, emissive) : lit;
    }

    internal static void DrawUnit(int idx, Projectile p, Color lightColor, float aimAngle, float recoil, bool orderActive, int orderTimer)
    {
        if (Main.dedServ) return;

        float flash = BattleEffects.Flash;
        bool reduced = BattleEffects.Reduced;
        Vector2 pos = ArsenalFx.Snap2(p.Center);
        float t = Main.GameUpdateCount * 0.1f + p.whoAmI * 1.37f;
        int dir = MathF.Cos(aimAngle) >= 0f ? 1 : -1;

        Color dk = Lit(DarkFor(idx), lightColor, 0.08f);
        Color md = Lit(PrimaryFor(idx), lightColor, 0.12f);
        Color lt = Lit(LightFor(idx), lightColor, 0.22f);
        Color ac = AccentFor(idx) * (orderActive ? 1f : (0.72f + 0.28f * flash));

        // Crisp tactical aura ring during active Alt Order so player immediately reads maneuvers
        if (orderActive)
        {
            float pulse = 0.65f + 0.35f * MathF.Sin(Main.GameUpdateCount * 0.45f);
            ArsenalFx.ShockRing(pos, 22f + pulse * 4f, md, ac, 2f, reduced ? 10 : 14, 0.72f * flash);
        }

        switch (idx)
        {
            case 0: // 70 Iron Servitor-Skull
            {
                Vector2 bob = new(0f, MathF.Sin(t * 1.1f) * 3f);
                Vector2 head = pos + bob;
                // Dangling 3-segment spinal cable
                Vector2 prev = head + new Vector2(-dir * 2f, 8f);
                for (int s = 1; s <= 3; s++)
                {
                    float sway = MathF.Sin(t * 1.6f - s * 0.9f) * (2f + s * 1.5f) - p.velocity.X * 0.4f;
                    Vector2 next = prev + new Vector2(sway, 5f);
                    ArsenalFx.PixelLine(prev, next, Ink, 6f);
                    ArsenalFx.PixelLine(prev, next, dk, 2f);
                    prev = next;
                }
                // Cranium dome + lower jaw + glowing amber optical eye
                ArsenalFx.PixelRect(head, 20f, 18f, 0f, Ink);
                ArsenalFx.PixelRect(head + new Vector2(0f, -2f), 16f, 12f, 0f, lt);
                ArsenalFx.PixelRect(head + new Vector2(-dir * 3f, -2f), 8f, 10f, 0f, md);
                ArsenalFx.PixelRect(head + new Vector2(dir * 2f, 5f), 10f, 4f, 0f, dk);
                Vector2 eye = head + aimAngle.ToRotationVector2() * 5f + new Vector2(0f, -1f);
                ArsenalFx.PixelRect(eye, 6f, 6f, 0f, Ink);
                ArsenalFx.PixelRect(eye, 4f, 4f, 0f, ac);
                // Searchlight telegraph cone during order charge
                if (orderActive && orderTimer > 6)
                {
                    Vector2 aimDir = aimAngle.ToRotationVector2();
                    ArsenalFx.PixelLine(eye, eye + aimDir * 110f, ac * (0.45f * flash), 4f);
                }
                break;
            }

            case 1: // 71 Brass Tarantula Tripod (Grounded Sentry)
            {
                Vector2 footL = pos + new Vector2(-14f, 12f);
                Vector2 footR = pos + new Vector2(14f, 12f);
                Vector2 hub = pos + new Vector2(0f, 2f);
                // Braced tripod legs
                ArsenalFx.PixelLine(hub, footL, Ink, 8f);
                ArsenalFx.PixelLine(hub, footL, dk, 4f);
                ArsenalFx.PixelLine(hub, footR, Ink, 8f);
                ArsenalFx.PixelLine(hub, footR, dk, 4f);
                ArsenalFx.PixelLine(hub, pos + new Vector2(0f, 12f), Ink, 6f);
                ArsenalFx.PixelLine(hub, pos + new Vector2(0f, 12f), md, 2f);
                // Rotating twin autocannon barrels with kick recoil
                Vector2 aimDir = aimAngle.ToRotationVector2();
                Vector2 perp = new(-aimDir.Y, aimDir.X);
                Vector2 turret = pos + new Vector2(0f, -4f) - aimDir * (recoil * 5f);
                Color barrelCol = orderActive ? ac : lt;
                for (int b = -1; b <= 1; b += 2)
                {
                    Vector2 b0 = turret + perp * (b * 3f);
                    Vector2 b1 = b0 + aimDir * 22f;
                    ArsenalFx.PixelLine(b0, b1, Ink, 6f);
                    ArsenalFx.PixelLine(b0, b1, barrelCol, 2f);
                }
                // Riveted brass turret housing & crimson targeting slit
                ArsenalFx.PixelRect(turret, 20f, 14f, 0f, Ink);
                ArsenalFx.PixelRect(turret, 16f, 10f, 0f, md);
                ArsenalFx.PixelRect(turret + new Vector2(0f, -3f), 14f, 4f, 0f, lt);
                ArsenalFx.PixelRect(turret + aimDir * 4f, 6f, 4f, 0f, ac);
                break;
            }

            case 2: // 72 Chitin Ripper-Mite (0.5-slot leaping swarm unit)
            {
                float stride = MathF.Sin(Main.GameUpdateCount * 0.45f + p.whoAmI * 2.1f);
                int face = p.velocity.X != 0f ? MathF.Sign(p.velocity.X) : dir;
                float tilt = Math.Clamp(p.velocity.Y * 0.05f * face, -0.45f, 0.45f);
                // Scampering legs
                for (int leg = -1; leg <= 1; leg++)
                {
                    float ox = leg * 5f;
                    float swing = stride * (leg == 0 ? -3f : 3f);
                    Vector2 hip = pos + new Vector2(ox, 2f);
                    Vector2 claw = pos + new Vector2(ox + swing, 10f);
                    ArsenalFx.PixelLine(hip, claw, Ink, 4f);
                    ArsenalFx.PixelLine(hip, claw, dk, 2f);
                }
                // Carapace + pale bone dorsal crest + chartreuse venom gland
                ArsenalFx.PixelRect(pos, 18f, 12f, tilt, Ink);
                ArsenalFx.PixelRect(pos, 14f, 8f, tilt, md);
                ArsenalFx.PixelRect(pos + new Vector2(-face * 2f, -4f), 10f, 4f, tilt, lt);
                ArsenalFx.PixelRect(pos + new Vector2(-face * 3f, 0f), 4f, 4f, tilt, ac);
                // Snapping mandibles
                Vector2 jaw = pos + new Vector2(face * 9f, 1f);
                float snap = orderActive ? 4f : (2f + MathF.Abs(stride) * 2f);
                ArsenalFx.PixelLine(jaw, jaw + new Vector2(face * 5f, -snap), lt, 2f);
                ArsenalFx.PixelLine(jaw, jaw + new Vector2(face * 5f, snap), lt, 2f);
                break;
            }

            case 3: // 73 Azure Shield-Drone (Saucer-disc escort)
            {
                Vector2 bob = new(0f, MathF.Sin(t * 1.2f) * 3f);
                Vector2 c = pos + bob;
                // Ventral emitter fins
                ArsenalFx.PixelRect(c + new Vector2(0f, 7f), 12f, 8f, 0f, Ink);
                ArsenalFx.PixelRect(c + new Vector2(0f, 7f), 8f, 4f, 0f, dk);
                // Saucer disc hull
                ArsenalFx.PixelRect(c, 28f, 12f, 0f, Ink);
                ArsenalFx.PixelRect(c, 24f, 8f, 0f, md);
                ArsenalFx.PixelRect(c + new Vector2(0f, -3f), 16f, 4f, 0f, lt);
                // Orbiting cyan hardlight rim nodes
                float orbit = Main.GameUpdateCount * (orderActive ? 0.28f : 0.11f) + p.whoAmI;
                for (int k = 0; k < 2; k++)
                {
                    float a = orbit + k * MathHelper.Pi;
                    Vector2 node = c + new Vector2(MathF.Cos(a) * 14f, MathF.Sin(a) * 4f);
                    ArsenalFx.PixelRect(node, 4f, 4f, 0f, ac);
                }
                // Front interlocking hardlight barrier arc during alt order
                if (orderActive)
                {
                    Vector2 fwd = aimAngle.ToRotationVector2();
                    Vector2 perp = new(-fwd.Y, fwd.X);
                    Vector2 shieldCenter = c + fwd * 18f;
                    ArsenalFx.PixelLine(shieldCenter - perp * 20f, shieldCenter + perp * 20f, Ink, 8f);
                    ArsenalFx.PixelLine(shieldCenter - perp * 18f, shieldCenter + perp * 18f, ac * flash, 4f);
                }
                break;
            }

            case 4: // 74 Sanctum Brazier Pylon (Grounded Flame Sentry)
            {
                // Pedestal & gothic iron pillar
                ArsenalFx.PixelRect(pos + new Vector2(0f, 16f), 22f, 8f, 0f, Ink);
                ArsenalFx.PixelRect(pos + new Vector2(0f, 16f), 18f, 4f, 0f, dk);
                ArsenalFx.PixelRect(pos + new Vector2(0f, 2f), 10f, 24f, 0f, Ink);
                ArsenalFx.PixelRect(pos + new Vector2(0f, 2f), 6f, 20f, 0f, dk);
                // Gilded crossbar & swaying crimson banner strips
                ArsenalFx.PixelRect(pos + new Vector2(0f, -4f), 20f, 6f, 0f, Ink);
                ArsenalFx.PixelRect(pos + new Vector2(0f, -4f), 16f, 2f, 0f, md);
                float sway = MathF.Sin(t * 1.4f) * 3f;
                ArsenalFx.PixelLine(pos + new Vector2(-6f, -2f), pos + new Vector2(-6f + sway, 10f), new Color(186, 40, 52), 2f);
                ArsenalFx.PixelLine(pos + new Vector2(6f, -2f), pos + new Vector2(6f + sway, 10f), new Color(186, 40, 52), 2f);
                // Brazier basket + roaring animated flame
                Vector2 bowl = pos + new Vector2(0f, -12f);
                ArsenalFx.PixelRect(bowl, 18f, 10f, 0f, Ink);
                ArsenalFx.PixelRect(bowl, 14f, 6f, 0f, md);
                float fH = (orderActive ? 18f : 10f) + MathF.Sin(Main.GameUpdateCount * 0.35f + p.whoAmI) * 3f;
                ArsenalFx.PixelRect(bowl + new Vector2(0f, -6f), 12f, fH, 0f, ac * flash);
                ArsenalFx.PixelRect(bowl + new Vector2(0f, -5f), 6f, fH * 0.6f, 0f, lt);
                break;
            }

            case 5: // 75 Emerald Scarab Construct
            {
                float rot = aimAngle;
                Vector2 fwd = rot.ToRotationVector2();
                Vector2 perp = new(-fwd.Y, fwd.X);
                float scurry = MathF.Sin(Main.GameUpdateCount * 0.4f + p.whoAmI) * 3f;
                // Splayed articulated legs
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector2 l1 = pos + perp * (s * 6f) + fwd * 4f;
                    Vector2 l2 = pos + perp * (s * 14f) + fwd * (6f + scurry * s);
                    ArsenalFx.PixelLine(l1, l2, Ink, 4f);
                    ArsenalFx.PixelLine(l1, l2, dk, 2f);
                    Vector2 r1 = pos + perp * (s * 6f) - fwd * 4f;
                    Vector2 r2 = pos + perp * (s * 13f) - fwd * (6f - scurry * s);
                    ArsenalFx.PixelLine(r1, r2, Ink, 4f);
                    ArsenalFx.PixelLine(r1, r2, dk, 2f);
                }
                // Faceted obsidian-jade diamond body + emerald gauss core
                ArsenalFx.PixelRect(pos, 20f, 14f, rot, Ink);
                ArsenalFx.PixelRect(pos, 16f, 10f, rot, dk);
                ArsenalFx.PixelRect(pos, 12f, 6f, rot, md);
                ArsenalFx.PixelRect(pos + fwd * 2f, 6f, 4f, rot, ac);
                if (orderActive)
                {
                    ArsenalFx.PixelLine(pos + fwd * 8f, pos + fwd * 120f, ac * (0.5f * flash), 2f);
                }
                break;
            }

            case 6: // 76 Scrap Deff-Kopter
            {
                int face = p.velocity.X != 0f ? MathF.Sign(p.velocity.X) : dir;
                float pitch = Math.Clamp(p.velocity.X * 0.03f, -0.3f, 0.3f);
                // Tail boom & hazard stabilizer
                Vector2 tail = pos + new Vector2(-face * 18f, -2f);
                ArsenalFx.PixelLine(pos, tail, Ink, 8f);
                ArsenalFx.PixelLine(pos, tail, dk, 4f);
                ArsenalFx.PixelRect(tail + new Vector2(0f, -4f), 6f, 10f, 0f, lt);
                // Riveted junk fuselage
                ArsenalFx.PixelRect(pos, 24f, 14f, pitch, Ink);
                ArsenalFx.PixelRect(pos, 20f, 10f, pitch, md);
                ArsenalFx.PixelRect(pos + new Vector2(face * 4f, -2f), 8f, 4f, pitch, lt);
                ArsenalFx.PixelRect(pos + new Vector2(face * 6f, 2f), 6f, 4f, pitch, ac);
                // Strapped under-belly bomb
                ArsenalFx.PixelRect(pos + new Vector2(0f, 9f), 10f, 6f, pitch, Ink);
                ArsenalFx.PixelRect(pos + new Vector2(0f, 9f), 6f, 2f, pitch, orderActive ? ac : SlateLight);
                // Rapidly spinning overhead rotor blades (oscillating span)
                float spinW = 14f + MathF.Abs(MathF.Sin(Main.GameUpdateCount * 0.72f + p.whoAmI)) * 26f;
                Vector2 mast = pos + new Vector2(0f, -11f);
                ArsenalFx.PixelLine(pos + new Vector2(0f, -6f), mast, Ink, 4f);
                ArsenalFx.PixelRect(mast, spinW + 4f, 4f, 0f, Ink);
                ArsenalFx.PixelRect(mast, spinW, 2f, 0f, orderActive ? ac : lt);
                break;
            }

            case 7: // 77 Vox-Wing Interceptor
            {
                float rot = aimAngle;
                Vector2 fwd = rot.ToRotationVector2();
                Vector2 perp = new(-fwd.Y, fwd.X);
                // Swept delta wings
                Vector2 nose = pos + fwd * 14f;
                Vector2 wingL = pos - fwd * 8f - perp * 14f;
                Vector2 wingR = pos - fwd * 8f + perp * 14f;
                ArsenalFx.PixelLine(nose, wingL, Ink, 8f);
                ArsenalFx.PixelLine(nose, wingR, Ink, 8f);
                ArsenalFx.PixelLine(nose, wingL, md, 4f);
                ArsenalFx.PixelLine(nose, wingR, md, 4f);
                // Gilded spine & twin cyan ion engine plumes
                ArsenalFx.PixelLine(pos - fwd * 10f, nose, lt, 4f);
                Vector2 engL = pos - fwd * 10f - perp * 5f;
                Vector2 engR = pos - fwd * 10f + perp * 5f;
                float flame = (orderActive ? 14f : 8f) + (Main.GameUpdateCount % 4);
                ArsenalFx.PixelLine(engL, engL - fwd * flame, new Color(86, 238, 255) * flash, 2f);
                ArsenalFx.PixelLine(engR, engR - fwd * flame, new Color(86, 238, 255) * flash, 2f);
                // Crimson markerlight pod at nose
                ArsenalFx.PixelRect(nose, 4f, 4f, rot, ac);
                break;
            }

            case 8: // 78 Arc-Coil Tesla Spire (Grounded Sentry)
            {
                // Gear-toothed bronze pedestal
                ArsenalFx.PixelRect(pos + new Vector2(0f, 16f), 24f, 8f, 0f, Ink);
                ArsenalFx.PixelRect(pos + new Vector2(0f, 16f), 20f, 4f, 0f, md);
                // Copper central mast
                ArsenalFx.PixelRect(pos, 10f, 28f, 0f, Ink);
                ArsenalFx.PixelRect(pos, 6f, 24f, 0f, dk);
                // 3 stacked ceramic insulator rings
                for (int r = 0; r < 3; r++)
                {
                    float y = 8f - r * 8f;
                    float w = 18f - r * 2f;
                    ArsenalFx.PixelRect(pos + new Vector2(0f, y), w + 4f, 6f, 0f, Ink);
                    ArsenalFx.PixelRect(pos + new Vector2(0f, y), w, 2f, 0f, r == 2 && orderActive ? ac : lt);
                }
                // Crackling crown orb & animated micro-arcs
                Vector2 crown = pos + new Vector2(0f, -16f);
                ArsenalFx.PixelRect(crown, 12f, 12f, MathHelper.PiOver4, Ink);
                ArsenalFx.PixelRect(crown, 8f, 8f, MathHelper.PiOver4, ac * flash);
                if (!reduced || orderActive)
                {
                    int seed = (int)(Main.GameUpdateCount / 4) + p.whoAmI * 19;
                    Vector2 sparkEnd = crown + new Vector2(ArsenalFx.HashSigned(seed) * 14f, ArsenalFx.HashSigned(seed + 7) * 12f);
                    ArsenalFx.JaggedBolt(crown, sparkEnd, ac, Color.White, 2f, 4f, seed, 3, 0.7f * flash);
                }
                break;
            }

            case 9: // 79 Warp-Glass Familiar
            {
                Vector2 c = pos + new Vector2(0f, MathF.Sin(t * 1.3f) * 3f);
                // Counter-rotating gilded astrolabe ring pips
                float rotA = Main.GameUpdateCount * (orderActive ? 0.18f : 0.08f) + p.whoAmI;
                for (int k = 0; k < 4; k++)
                {
                    float a = rotA + k * MathHelper.PiOver2;
                    Vector2 pip = c + new Vector2(MathF.Cos(a) * 15f, MathF.Sin(a) * 15f);
                    ArsenalFx.PixelRect(pip, 6f, 6f, a, Ink);
                    ArsenalFx.PixelRect(pip, 2f, 2f, a, lt);
                }
                // Faceted violet-obsidian diamond eye
                ArsenalFx.PixelRect(c, 18f, 18f, MathHelper.PiOver4, Ink);
                ArsenalFx.PixelRect(c, 14f, 14f, MathHelper.PiOver4, dk);
                ArsenalFx.PixelRect(c, 10f, 10f, MathHelper.PiOver4, md);
                ArsenalFx.PixelRect(c + aimAngle.ToRotationVector2() * 2f, 4f, 6f, 0f, ac * flash);
                break;
            }

            case 10: // 80 Automaton Siege-Strider (Heavy 2-Slot Walking Mech)
            {
                int face = MathF.Cos(aimAngle) >= 0f ? 1 : -1;
                bool moving = MathF.Abs(p.velocity.X) > 0.6f;
                float walk = moving ? MathF.Sin(Main.GameUpdateCount * 0.28f + p.whoAmI) : 0f;
                bool airborne = MathF.Abs(p.velocity.Y) > 1.2f;

                // Animated hinged piston legs
                for (int leg = -1; leg <= 1; leg += 2)
                {
                    float stepX = leg * 7f + walk * leg * 6f;
                    float stepY = 20f - (moving ? MathF.Max(0f, -walk * leg) * 4f : 0f);
                    Vector2 hip = pos + new Vector2(leg * 6f, 4f);
                    Vector2 foot = pos + new Vector2(stepX, stepY);
                    ArsenalFx.PixelLine(hip, foot, Ink, 10f);
                    ArsenalFx.PixelLine(hip, foot, dk, 6f);
                    ArsenalFx.PixelRect(foot, 10f, 6f, 0f, md);
                }
                // Jet-pack thrusters when leaping/flying to owner
                if (airborne)
                {
                    Vector2 jet = pos + new Vector2(-face * 10f, 4f);
                    ArsenalFx.PixelLine(jet, jet + new Vector2(-face * 4f, 14f), ac * flash, 6f);
                    ArsenalFx.PixelLine(jet, jet + new Vector2(-face * 2f, 10f), Color.White * flash, 2f);
                }
                // Heavy armored torso & shoulder missile pod
                ArsenalFx.PixelRect(pos + new Vector2(0f, -4f), 26f, 22f, 0f, Ink);
                ArsenalFx.PixelRect(pos + new Vector2(0f, -4f), 22f, 18f, 0f, dk);
                ArsenalFx.PixelRect(pos + new Vector2(0f, -6f), 18f, 10f, 0f, md);
                // Shoulder rocket rack
                Vector2 rack = pos + new Vector2(-face * 10f, -15f);
                ArsenalFx.PixelRect(rack, 12f, 10f, 0f, Ink);
                ArsenalFx.PixelRect(rack, 8f, 6f, 0f, lt);
                ArsenalFx.PixelRect(rack + new Vector2(face * 2f, 0f), 4f, 4f, 0f, ac);
                // Domed visor head
                Vector2 head = pos + new Vector2(face * 2f, -15f);
                ArsenalFx.PixelRect(head, 12f, 10f, 0f, Ink);
                ArsenalFx.PixelRect(head, 8f, 6f, 0f, lt);
                ArsenalFx.PixelRect(head + new Vector2(face * 3f, -1f), 4f, 2f, 0f, ac);
                // Rotary autocannon arm
                Vector2 aimDir = aimAngle.ToRotationVector2();
                Vector2 gunBase = pos + new Vector2(face * 8f, -2f) - aimDir * (recoil * 5f);
                Vector2 gunTip = gunBase + aimDir * 24f;
                ArsenalFx.PixelLine(gunBase, gunTip, Ink, 10f);
                ArsenalFx.PixelLine(gunBase, gunTip, orderActive ? ac : lt, 4f);
                break;
            }

            default: // 81 Aurelian Relay Monolith (Hovering Endgame Sentry)
            {
                Vector2 c = pos + new Vector2(0f, MathF.Sin(t * 0.9f) * 4f);
                // Counter-rotating gilded orbital halo pips
                float rot = Main.GameUpdateCount * (orderActive ? 0.14f : 0.055f) + p.whoAmI;
                for (int k = 0; k < 6; k++)
                {
                    float a = rot + k * (MathHelper.TwoPi / 6f);
                    Vector2 orb = c + new Vector2(MathF.Cos(a) * 20f, MathF.Sin(a) * 8f - 4f);
                    ArsenalFx.PixelRect(orb, 6f, 6f, 0f, Ink);
                    ArsenalFx.PixelRect(orb, 2f, 2f, 0f, lt);
                }
                // Tapered obsidian & sovereign gold gothic obelisk
                ArsenalFx.PixelRect(c + new Vector2(0f, 4f), 16f, 34f, 0f, Ink);
                ArsenalFx.PixelRect(c + new Vector2(0f, 4f), 12f, 30f, 0f, dk);
                ArsenalFx.PixelRect(c + new Vector2(0f, 4f), 6f, 26f, 0f, md);
                // Radiant white-gold apex crystal
                Vector2 apex = c + new Vector2(0f, -18f);
                ArsenalFx.PixelRect(apex, 12f, 12f, MathHelper.PiOver4, Ink);
                ArsenalFx.PixelRect(apex, 8f, 8f, MathHelper.PiOver4, lt);
                ArsenalFx.PixelRect(apex, 4f, 4f, 0f, ac * flash);
                // Ascending orbital beam lock when executing Triangulation Lance
                if (orderActive)
                {
                    ArsenalFx.PixelLine(apex, apex - Vector2.UnitY * 220f, md * (0.65f * flash), 6f);
                    ArsenalFx.PixelLine(apex, apex - Vector2.UnitY * 220f, ac * (0.85f * flash), 2f);
                }
                break;
            }
        }
    }

    // =========================================================================
    // 3. Beam & Area Visual Helpers
    // =========================================================================

    internal static void DrawCohortBeam(Vector2 start, Vector2 end, int style, float fade, int seed)
    {
        if (Main.dedServ || fade <= 0.02f) return;
        float flash = BattleEffects.Flash;
        bool reduced = BattleEffects.Reduced;

        // Style: 0 Searchlight, 1 GaussLance, 2 ChainLightning, 3 WarpPrism, 4 SolarLance, 5 SiegeOverdrive
        (Color outer, Color mid, Color core, float baseW, bool jagged) = style switch
        {
            0 => (new Color(148, 94, 24), new Color(255, 196, 62), new Color(255, 248, 210), 6f, false),
            1 => (new Color(22, 92, 54), new Color(72, 255, 136), new Color(224, 255, 236), 8f, false),
            2 => (new Color(32, 112, 168), new Color(84, 244, 255), Color.White, 6f, true),
            3 => (new Color(88, 36, 168), new Color(134, 232, 255), new Color(246, 224, 255), 8f, false),
            4 => (new Color(172, 118, 24), new Color(248, 216, 108), new Color(255, 252, 224), 10f, false),
            _ => (new Color(168, 42, 32), new Color(255, 128, 52), new Color(255, 244, 196), 8f, false),
        };

        float width = MathF.Max(2f, baseW * (0.45f + 0.55f * fade));
        if (jagged)
        {
            ArsenalFx.JaggedBolt(start, end, mid, core, width, 12f, seed, reduced ? 4 : 7, fade);
            return;
        }

        if (!reduced)
            ArsenalFx.PixelLine(start, end, new Color(mid.R, mid.G, mid.B, 0) * (0.24f * fade * flash), width + 8f);

        ArsenalFx.PixelLine(start, end, Ink * (0.8f * fade), width + 4f);
        ArsenalFx.PixelLine(start, end, outer * (0.92f * fade), width + 2f);
        ArsenalFx.PixelLine(start, end, mid * (0.95f * fade * (0.72f + 0.28f * flash)), width);
        if (width >= 4f)
            ArsenalFx.PixelLine(start, end, core * (fade * (0.68f + 0.32f * flash)), MathF.Max(2f, width * 0.42f));

        if (fade > 0.5f)
        {
            ArsenalFx.PixelRect(end, width + 6f, width + 6f, MathHelper.PiOver4, Ink * (0.8f * fade));
            ArsenalFx.PixelRect(end, width + 2f, width + 2f, MathHelper.PiOver4, core * (fade * flash));
        }
    }
}
