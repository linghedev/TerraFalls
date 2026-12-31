using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Support;

namespace Warhammer40kMod.Content.Projectiles;

// The neutral marker lives on the server. Friendly hits, the supply handoff
// and the operator's own blast exposure are separate and occur just once.
public sealed class Inbound : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Support/OrbitalTargeter";
    private Order Kind => (Order)(int)Projectile.ai[0];
    private int Age => (int)Projectile.ai[1];
    private int Caller => (int)Projectile.ai[2] - 1;
    private Vector2 Site => Projectile.Center;
    private Vector2 Aircraft => Site + new Vector2(-1052f + 12.25f * Age, -298f - .002f * (Age - 89f) * (Age - 89f));
    private Vector2 Pod => Site - Vector2.UnitY * (740f * (1f - MathF.Pow(Math.Min(Age / 80f, 1f), 1.52f)));
    private bool _exposed;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1700;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 4;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 300;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        if ((uint)Caller >= Main.maxPlayers || !Main.player[Caller].active)
        {
            Projectile.Kill();
            return;
        }
        ++Projectile.ai[1];
        if (Age == 3) BattleEffects.Play("Lock", Site, .82f);
        switch (Kind)
        {
            case Order.Supply: Drop(); break;
            case Order.Airstrike: Strafe(); break;
            case Order.Orbital: Strike(); break;
            default: Projectile.Kill(); break;
        }
    }

    private void Drop()
    {
        if (Age == 18) BattleEffects.Play("Missile", Site, .72f, -.42f);
        if (Age == 52) BattleEffects.Play("Boost", Pod, .62f, -.25f);
        if (Age < 80 && !Main.dedServ)
        {
            BattleEffects.Sparks(Pod, DustID.Torch, 6, 3, 1.6f, Vector2.UnitY * 5.2f);
            Lighting.AddLight(Pod, 1f, .52f, .22f);
            if (Age > 54 && Age % 2 == 0)
            {
                float r = (Age - 54) / 26f;
                for (int side = -1; side <= 1; side += 2)
                    BattleEffects.Sparks(Site + new Vector2(side * (12f + r * 30f), -4f), DustID.Smoke, 2, 1.4f, 1.2f,
                        new Vector2(side * 3.5f, -1.2f));
            }
        }
        if (Age == 80)
        {
            if (!Main.dedServ)
            {
                BattleEffects.Play("Landing", Site, .88f, -.1f);
                BattleEffects.Kick(Site, 8.5f, 1100f);
                BattleEffects.Burst(Site - Vector2.UnitY * 7f, Color.Gold, 28, 9);
                BattleEffects.Sparks(Site, DustID.Smoke, 30, 6, 1.7f, -Vector2.UnitY * 4f);
                EngineEffects.SpawnShockwave(Site, 12f, 96f, Color.Gold, Color.LightYellow, 16, grounded: true);
                EngineEffects.SpawnDebris(Site - Vector2.UnitY * 4f, 14, 2.8f, 7.2f,
                    new Color(72, 76, 86), Color.Orange, -4.2f);
                EngineEffects.SpawnSmoke(Site - Vector2.UnitY * 6f, 8, 26f, 1.6f,
                    new Color(44, 48, 58), new Color(180, 145, 85), 10f, 40);
                EngineEffects.SpawnScorch(Site, 44f, Color.Orange, 180);
            }
        }
        if (Age is >= 88 and <= 116 && Age % 7 == 0 && !Main.dedServ)
        {
            BattleEffects.Play("Servo", Site, .36f, .08f);
            EngineEffects.SpawnSmoke(Site - Vector2.UnitY * 26f, 2, 18f, 1.4f,
                new Color(110, 120, 138), Color.LightGoldenrodYellow, 7f, 22);
        }
        if (Age == 119)
        {
            BattleEffects.Play("Supply", Site, .76f);
            if (!Main.dedServ)
                BattleEffects.Burst(Site - Vector2.UnitY * 48f, Color.Gold, 16, 6);
            if (Main.netMode != NetmodeID.MultiplayerClient)
                Item.NewItem(Projectile.GetSource_FromThis(), Site - Vector2.UnitY * 67f, ModContent.ItemType<SupplyCrate>());
        }
        if (Age >= 212) Projectile.Kill();
    }

    private void Strafe()
    {
        if (Age == 33) BattleEffects.Play("Plane", Site, .96f);
        if (Age == 84 && !Main.dedServ)
        {
            // Thunderwing overhead sonic pass rumble.
            BattleEffects.Kick(Site, 3.8f, 1250f);
            BattleEffects.Play("Burst", Site, .36f, -.44f);
        }

        Vector2 jet = Aircraft;
        if (!Main.dedServ)
        {
            // Target smoke flare rising from the designated center of the bombing corridor.
            if (Age < 118 && Age % 4 == 0)
            {
                BattleEffects.Sparks(Site - Vector2.UnitY * 4f, DustID.Torch, 2, 1.4f, 1.15f, new Vector2(Main.rand.NextFloat(-.6f, .6f), -2.8f));
                EngineEffects.SpawnSmoke(Site - Vector2.UnitY * 8f, 1, 6f, 2.2f,
                    new Color(92, 46, 46), new Color(255, 115, 55), 8f, 34);
                Lighting.AddLight(Site - Vector2.UnitY * 12f, .85f, .32f, .14f);
            }
            // Twin Thunderwing thruster exhausts.
            BattleEffects.Sparks(jet - new Vector2(78f, 5f), DustID.IceTorch, 4, 2f, 1.65f, -Vector2.UnitX * 5.6f);
            BattleEffects.Sparks(jet - new Vector2(74f, -3f), DustID.Torch, 2, 1.5f, 1.2f, -Vector2.UnitX * 4.5f);
            Lighting.AddLight(jet - new Vector2(74f, 2f), .45f, .78f, 1.15f);
        }

        // 8 staggered carpet-bombing rockets matching the 8 exact marked corridor lanes.
        if (Age is >= 54 and <= 117 && (Age - 54) % 9 == 0)
        {
            int lane = (Age - 54) / 9;
            Vector2 point = Site + new Vector2((lane - 3.5f) * 64f, -10f);
            Vector2 origin = jet + new Vector2(14f, 30f);
            Vector2 dir = (point - origin).SafeNormalize(Vector2.UnitY);
            FieldOrders.Friendly(Main.player[Caller], origin, dir * 14.2f,
                ModContent.ProjectileType<SupportRocket>(), 185, 7f, point.X, point.Y, 0f);
            if (!Main.dedServ)
            {
                BattleEffects.Play("Missile", origin, .48f, -.04f + lane * .018f);
                BattleEffects.Sparks(origin, DustID.Torch, 6, 2.4f, 1.25f, dir * 3f);
            }
        }
        if (Age >= 198) Projectile.Kill();
    }

    private void Strike()
    {
        // Beat 1: Designation klaxons (Age 1..84).
        if (Age == 36) BattleEffects.Play("Alarm", Site, .62f, -.06f);
        if (Age == 72) BattleEffects.Play("Alarm", Site, .72f, .14f);

        // Beat 2: Brief orbital focus / charge-up (Age 85..119).
        if (Age == 88) BattleEffects.Play("Overload", Site, .66f, -.32f);
        if (Age == 98) BattleEffects.Play("Strike", Site, 1f, -.04f);
        if (Age is >= 85 and < 120 && !Main.dedServ)
        {
            float charge = (Age - 85) / 35f;
            // Atmospheric hush: cool storm-cyan ambient dim right before the sky tears open.
            EngineEffects.PulseAmbient(Site, new Color(36, 78, 128), .10f + .10f * charge, 2000f, 3, .92f);
            Lighting.AddLight(Site - Vector2.UnitY * 40f, new Vector3(.28f, .68f, 1.05f) * (.5f + charge));
            // Upward ionized pebbles and static arcs pulling toward the beam axis.
            if (Age % 2 == 0)
            {
                float sx = Main.rand.NextFloat(-SupportPulse.OrbitalHalfWidth, SupportPulse.OrbitalHalfWidth);
                BattleEffects.Sparks(Site + new Vector2(sx, -4f), DustID.Electric, 3, 2.2f, 1.25f, new Vector2(-sx * .04f, -3.8f));
            }
            if (Age == 112) BattleEffects.Kick(Site, 2.6f, 1300f);
        }

        // Beat 3: Cataclysmic Orbital Lance Detonation (Age == 120).
        if (Age == 120)
        {
            // Authoritative strongest-tier damage: vertical lance column + expanding ground shockwave collar.
            FieldOrders.Friendly(Main.player[Caller], Site, Vector2.Zero,
                ModContent.ProjectileType<SupportPulse>(), 420, 12f, 1f);
            FieldOrders.Friendly(Main.player[Caller], Site, Vector2.Zero,
                ModContent.ProjectileType<SupportPulse>(), 240, 11f, 4f);

            if (!Main.dedServ)
            {
                BattleEffects.Play("Hammer", Site, .96f, -.38f);
                BattleEffects.Play("Burst", Site, .90f, -.32f);
                BattleEffects.Kick(Site, 14f, 1850f);
                BattleEffects.Burst(Site - Vector2.UnitY * 12f, Color.LightCyan, 24, 13);
                EngineEffects.PulseAmbient(Site, new Color(175, 240, 255), .28f, 2200f, 7, .91f);
                // Multi-wave ground shock expansion matching SupportPulse.OrbitalShockRadius (215px).
                EngineEffects.SpawnShockwave(Site, 28f, SupportPulse.OrbitalShockRadius, Color.Cyan, Color.White, 22, grounded: true);
                EngineEffects.SpawnShockwave(Site, 16f, 162f, Color.DeepSkyBlue, Color.LightCyan, 16, grounded: true);
                EngineEffects.SpawnShockwave(Site - Vector2.UnitY * 14f, 20f, 145f, Color.LightCyan * .85f, Color.White, 14, grounded: false);
                // Heavy V-plume molten/stone shrapnel debris (bounces off terrain, zero tile edits).
                EngineEffects.SpawnDebris(Site - Vector2.UnitY * 6f, 38, 4.5f, 12.5f,
                    new Color(52, 60, 74), Color.LightCyan, -6.5f);
                // Billowing ash & ionized steam clouds flanking the crater.
                EngineEffects.SpawnSmoke(Site - Vector2.UnitY * 10f, 18, SupportPulse.OrbitalHalfWidth, 2.5f,
                    new Color(28, 34, 46), new Color(115, 220, 255), 14f, 58);
                // Persistent cooling scorch scar at exact impact footprint.
                EngineEffects.SpawnScorch(Site, SupportPulse.OrbitalHalfWidth + 14f, Color.Cyan, 280);
            }
        }

        // Sustained vertical lance beam & self-exposure check strictly inside SupportPulse.Column(Site).
        if (Age is >= 120 and < 170)
        {
            if (!_exposed && Main.myPlayer == Caller && !Main.LocalPlayer.dead &&
                SupportPulse.Column(Site).Intersects(Main.LocalPlayer.Hitbox))
            {
                _exposed = true;
                var reason = PlayerDeathReason.ByCustomReason(NetworkText.FromKey(Words.Root + "DeathMessages.Orbital", Main.LocalPlayer.name));
                Main.LocalPlayer.Hurt(reason, 105, 0);
            }
            if (!Main.dedServ)
            {
                float v = BattleEffects.Flash;
                for (int i = 0; i < 16; i++)
                    Lighting.AddLight(Site - new Vector2(0f, i * 54f), new Vector3(.48f, 1.05f, 1.55f) * v);
                int sparkSide = Main.rand.NextBool() ? 1 : -1;
                BattleEffects.Sparks(Site + new Vector2(sparkSide * Main.rand.Next(26, SupportPulse.OrbitalHalfWidth + 4), -4f),
                    DustID.Electric, 2, 4.5f, 1.15f, new Vector2(sparkSide * 4.2f, -3.6f));
                if (Age % 2 == 0)
                    BattleEffects.Sparks(Site + new Vector2(Main.rand.Next(-SupportPulse.OrbitalHalfWidth, SupportPulse.OrbitalHalfWidth + 1), -2f),
                        DustID.Smoke, 2, 5.5f, 1.75f, -Vector2.UnitY * 2.6f);

                if (Age > 120 && (Age - 120) % 12 == 0)
                {
                    BattleEffects.Kick(Site, 5.2f, 1400f);
                    EngineEffects.SpawnShockwave(Site, 24f, 175f, Color.DeepSkyBlue * .88f, Color.LightCyan, 15, grounded: true);
                    EngineEffects.SpawnSmoke(Site - Vector2.UnitY * 8f, 5, SupportPulse.OrbitalHalfWidth, 2.0f,
                        new Color(34, 40, 52), new Color(110, 210, 255), 11f, 44);
                    EngineEffects.SpawnDebris(Site - Vector2.UnitY * 4f, 6, 3.2f, 8.2f,
                        new Color(62, 68, 82), Color.Cyan, -4.8f);
                }
            }
        }

        // Beat 4: Residual ionized embers & heat haze (Age 170..224).
        if (Age is >= 170 and < 220 && !Main.dedServ && Age % 4 == 0)
        {
            float cool = 1f - (Age - 170) / 50f;
            Lighting.AddLight(Site - Vector2.UnitY * 32f, new Vector3(.22f, .56f, .82f) * cool);
            BattleEffects.Sparks(Site + new Vector2(Main.rand.NextFloat(-64f, 64f), -6f),
                DustID.Electric, 2, 2.2f, 1.05f, -Vector2.UnitY * 3.2f);
            EngineEffects.SpawnSmoke(Site - Vector2.UnitY * 6f, 2, 54f, 1.5f,
                new Color(38, 42, 52), new Color(95, 180, 220), 10f, 38);
        }

        if (Age >= 225) Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Age < 1) return false;
        if (Kind == Order.Supply) DrawDropPod();
        else if (Kind == Order.Airstrike) DrawAirstrike();
        else DrawLance();
        return false;
    }

    private void DrawDropPod()
    {
        var pod = FieldArt.Get("DropPod");
        Rectangle frame = pod.Frame(1, 5, 0, Math.Clamp((Age - 87) / 7, 0, 4));
        Vector2 pos = Pod - Main.screenPosition;
        float alpha = Math.Clamp((212 - Age) / 45f, 0f, 1f);
        Main.EntitySpriteDraw(pod, pos, frame, Color.White * alpha, 0f,
            new Vector2(frame.Width * .5f, frame.Height), 1f, SpriteEffects.None);
        if (Age < 80)
        {
            float t = Age / 80f;
            EngineEffects.GroundBrackets(Site - Vector2.UnitY * 3f, 40f, 22f, Color.Gold * .85f, 2f);
            BattleEffects.Sight(Site - Vector2.UnitY * 8f, 44f - 14f * t, Color.Gold, Age * .055f);
            EngineEffects.PixelBeam(Pod - Vector2.UnitY * 135f, Pod - Vector2.UnitY * 56f, Color.Orange, Color.LightYellow, 6f, .75f);
            if (Age > 48)
                EngineEffects.PixelBeam(Pod, Pod + Vector2.UnitY * 28f, Color.OrangeRed, Color.LightYellow, 10f, .85f);
        }
        else if (Age < 130)
        {
            float openGlow = MathF.Sin(MathHelper.Clamp((Age - 80) / 50f, 0f, 1f) * MathHelper.Pi);
            EngineEffects.PixelBox(Site - Vector2.UnitY * 34f, 16, 26, new Color(255, 220, 110, 0) * (openGlow * .55f * BattleEffects.Flash));
        }
    }

    private void DrawAirstrike()
    {
        Vector2 jetPos = Aircraft;
        float slope = -.004f * (Age - 89f);
        float bank = MathHelper.Clamp(slope * .22f, -.11f, .11f);
        var jet = FieldArt.Get("ThunderWing");
        Main.EntitySpriteDraw(jet, jetPos - Main.screenPosition, null, Color.White, bank, jet.Size() * .5f, 1f, SpriteEffects.None);

        // Twin glowing plasma/jet afterburners + wingtip slipstream streaks.
        Vector2 tail = jetPos - new Vector2(74f, 4f);
        EngineEffects.PixelBeam(tail - Vector2.UnitX * 78f, tail, Color.DeepSkyBlue, Color.LightCyan, 10f, .82f);
        BattleEffects.Line(jetPos - new Vector2(180f, 28f), jetPos - new Vector2(40f, 24f), Color.LightSkyBlue * .28f, 2f);
        BattleEffects.Line(jetPos - new Vector2(180f, -20f), jetPos - new Vector2(40f, -16f), Color.LightSkyBlue * .28f, 2f);

        // Hardpoint rocket launch flash during strafing pass.
        if (Age is >= 54 and <= 120 && (Age - 54) % 9 < 3)
        {
            Vector2 podMuzzle = jetPos + new Vector2(16f, 30f);
            EngineEffects.MuzzleFlash(podMuzzle, new Vector2(.35f, .93f), Color.OrangeRed, Color.LightYellow, 24f, 8f, 1f);
        }

        // Crisp 8-lane bombing corridor designation on the ground.
        if (Age < 126)
        {
            float fade = Age > 106 ? Math.Clamp((126 - Age) / 20f, 0f, 1f) : 1f;
            Vector2 pad = Site - Vector2.UnitY * 3f;
            float half = 224f;
            EngineEffects.GroundBrackets(pad, half + 16f, 20f, Color.OrangeRed * (.82f * fade), 2f);
            BattleEffects.Line(pad - Vector2.UnitX * half, pad + Vector2.UnitX * half, Color.OrangeRed * (.78f * fade), 3f);

            // Animated direction-of-attack chevrons sweeping left-to-right across the strip.
            float sweep = (Age * 9f) % 80f;
            for (int i = -2; i <= 2; i++)
            {
                float cx = pad.X + i * 80f + sweep - 40f;
                if (cx < pad.X - half || cx > pad.X + half) continue;
                Vector2 tip = new(cx, pad.Y - 8f);
                BattleEffects.Line(tip - new Vector2(8f, 6f), tip, Color.Gold * (.72f * fade), 2f);
                BattleEffects.Line(tip - new Vector2(8f, -6f), tip, Color.Gold * (.72f * fade), 2f);
            }

            // 8 exact lane markers highlighting sequentially right before impact.
            int activeLane = Age >= 54 ? (Age - 54) / 9 : -1;
            for (int lane = 0; lane < 8; lane++)
            {
                Vector2 lp = pad + new Vector2((lane - 3.5f) * 64f, 0f);
                bool armed = lane == activeLane || lane == activeLane + 1;
                Color lc = (armed ? Color.Gold : Color.OrangeRed) * ((armed ? .95f : .62f) * fade);
                BattleEffects.Line(lp - Vector2.UnitY * (armed ? 16f : 10f), lp + Vector2.UnitY * 2f, lc, armed ? 3f : 2f);
                if (armed) BattleEffects.Ring(lp - Vector2.UnitY * 4f, 14f, lc, 2f, 14);
            }
        }
    }

    private void DrawLance()
    {
        if (!EngineEffects.LegacyEffects)
        {
            OrbitalLanceRenderer.Draw(Site, Age);
            return;
        }

        Vector2 pad = Site - Vector2.UnitY * 3f;
        Vector2 sky = pad - Vector2.UnitY * SupportPulse.OrbitalSkyHeight;
        float half = SupportPulse.OrbitalHalfWidth;

        // Beat 1 & 2: Designation (Age < 85) + Orbital Focus Charge-Up (Age 85..119).
        if (Age < 120)
        {
            float t = Age / 120f;
            bool charging = Age >= 85;
            float chargeT = charging ? (Age - 85f) / 35f : 0f;

            // Exact ±76px hazard rails matching SupportPulse.Column(Site).
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 border = Vector2.UnitX * (side * half);
                Color railCol = charging
                    ? Color.Lerp(Color.OrangeRed, Color.Cyan, chargeT * .65f)
                    : Color.OrangeRed;
                BattleEffects.Line(pad + border, sky + border, railCol * (.48f + .42f * t), charging ? 3f : 2f);

                int speed = charging ? 4 : 2;
                for (int i = 0; i < 11; i++)
                {
                    Vector2 p = pad + border - Vector2.UnitY * (i * 44f + (Age * speed) % 44f);
                    BattleEffects.Line(p, p + new Vector2(-side * 10f, 11f), railCol * .88f, 3f);
                }
            }

            EngineEffects.GroundBrackets(pad, half, 32f, Color.Gold * .95f, 3f);
            BattleEffects.Line(pad - Vector2.UnitX * half, pad + Vector2.UnitX * half, Color.Orange * .95f, 5f);
            BattleEffects.Sight(pad - Vector2.UnitY * 42f, 76f - 42f * t, charging ? Color.LightCyan : Color.Gold, Age * .055f);

            // Central sky-to-ground designator laser thickening as charge peaks.
            float laserW = charging ? MathHelper.Lerp(3f, 16f, chargeT * chargeT) : 2f;
            EngineEffects.PixelBeam(sky, pad, Color.DeepSkyBlue, Color.LightCyan, laserW, .35f + .65f * t);

            // Beat 2 sky focus aperture & inward converging energy filaments.
            if (charging && !EngineEffects.LegacyEffects)
            {
                float lensY = Math.Max(Main.screenPosition.Y + 95f, pad.Y - 460f);
                Vector2 lens = new(pad.X, Math.Min(lensY, pad.Y - 140f));
                float rOuter = MathHelper.Lerp(96f, 22f, chargeT);
                EngineEffects.GroundEllipse(lens, rOuter, rOuter * .32f, Color.Cyan * (.85f * BattleEffects.Flash), 3f, 24);
                EngineEffects.GroundEllipse(lens, rOuter * .58f, rOuter * .18f, Color.White * .9f, 2f, 18);

                // Inward energy arcs pulling from exact ±76px borders into the core shaft.
                for (int i = 0; i < 6; i++)
                {
                    float y = pad.Y - 35f - ((Age * 14f + i * 110f) % 620f);
                    float side = i % 2 == 0 ? 1f : -1f;
                    Vector2 outerPt = new(pad.X + side * half * (1f - chargeT * .45f), y);
                    Vector2 innerPt = new(pad.X, y - 24f);
                    BattleEffects.Line(outerPt, innerPt, Color.LightCyan * (.65f * chargeT * BattleEffects.Flash), 2f);
                }
            }
            return;
        }

        // Beat 3 & 4: Full Orbital Lance Beam (Age 120..170) → Collapsing Ionized After-Channel (171..225).
        float fade;
        float coreScale;
        if (Age < 170)
        {
            float onset = MathHelper.Clamp((Age - 120) / 5f, .35f, 1f);
            fade = onset;
            coreScale = 1f;
        }
        else
        {
            fade = MathHelper.Clamp((215 - Age) / 45f, 0f, 1f);
            coreScale = fade * fade;
        }
        if (fade <= .01f) return;

        float shimmer = MathF.Cos(Age * .38f) * 4f;
        float flashMul = BattleEffects.Reduced ? .58f : .96f;

        // Outer ionized plasma sheath matches exact ±OrbitalHalfWidth (152px total width) 1:1!
        float sheathW = (half * 2f + shimmer) * coreScale;
        BattleEffects.Line(sky, pad, new Color(30, 175, 255, 0) * (.32f * fade * BattleEffects.Flash), sheathW * 1.18f);
        BattleEffects.Line(sky, pad, Color.DeepSkyBlue * (fade * flashMul), sheathW * .88f);
        BattleEffects.Line(sky, pad, Color.Cyan * (fade * flashMul), sheathW * .56f);
        BattleEffects.Line(sky, pad, Color.White * (fade * (BattleEffects.Reduced ? .82f : 1f)), Math.Max(4f, sheathW * .26f));

        // High-speed downward energy striations & helical plasma ribs inside the exact ±76px boundary.
        if (Age < 185)
        {
            int streaks = BattleEffects.Reduced ? 4 : 8;
            for (int i = 0; i < streaks; i++)
            {
                float x = MathF.Sin(i * 1.31f + Age * .14f) * (half - 6f) * coreScale;
                Vector2 start = sky + new Vector2(x, (Age * 34f + i * 137f) % 920f);
                BattleEffects.Line(start, start + Vector2.UnitY * 165f, Color.LightCyan * (fade * .9f), 3f);
            }
            // Boundary crackle rails showing exact damage edge at ±76px.
            for (int side = -1; side <= 1; side += 2)
            {
                float bx = side * (half - 2f) * coreScale;
                BattleEffects.Line(sky + Vector2.UnitX * bx, pad + Vector2.UnitX * bx, Color.LightCyan * (fade * .45f), 2f);
            }
        }

        // Ground Mach Crown impact flare & expanding collar at Site.
        if (Age < 188)
        {
            float crownW = (half * 2.5f) * coreScale;
            EngineEffects.GroundEllipse(pad, crownW * .55f, 20f * coreScale, Color.Cyan * (fade * .9f), 4f, 24);
            EngineEffects.GroundEllipse(pad, crownW * .34f, 11f * coreScale, Color.White * fade, 3f, 20);
            EngineEffects.PixelBox(pad - Vector2.UnitY * 8f, (int)Math.Max(8, sheathW * .9f), 14,
                Color.Lerp(Color.Cyan, Color.White, .7f) * (fade * .85f));
        }
    }
}
