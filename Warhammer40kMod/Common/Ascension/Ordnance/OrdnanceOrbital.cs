using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

// =============================================================================
// SEALWEAPON91: Staged Fleet Macro-Barrage Beacon & Descending Macro-Shells
// =============================================================================

/// <summary>
/// ai[0]: 0 = 5-shell rolling horizontal corridor barrage, 1 = 3-shell pinpoint danger-close salvo
/// ai[1]: horizontal sweep direction (+1 or -1)
/// </summary>
public sealed class OrdnanceBarrageBeaconProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Support/OrbitalTargeter";

    private bool Pinpoint => Projectile.ai[0] > 0.5f;
    private float SweepDir => Projectile.ai[1] >= 0f ? 1f : -1f;
    private int Age => (int)Projectile.localAI[0];

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 140;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        int age = (int)++Projectile.localAI[0];
        if (age == 1)
            Projectile.timeLeft = Pinpoint ? 96 : 138;

        int warnTicks = Pinpoint ? 34 : 52;
        int interval = Pinpoint ? 8 : 9;
        int totalShells = Pinpoint ? 3 : 5;

        if (age == 14 || (!Pinpoint && age == 34))
            BattleEffects.Play("Alarm", Projectile.Center, 0.58f, Pinpoint ? 0.16f : 0f, 2);

        if (age >= warnTicks && (age - warnTicks) % interval == 0)
        {
            int idx = (age - warnTicks) / interval;
            if (idx < totalShells && Projectile.owner == Main.myPlayer)
            {
                float offsetX = Pinpoint
                    ? (idx - 1) * 26f
                    : SweepDir * (idx - 2) * 86f;
                Vector2 targetPad = OrdnanceUtil.SnapToGround(Projectile.Center + new Vector2(offsetX, 0f), 14, 8);
                Vector2 skyOrigin = targetPad + new Vector2(-SweepDir * 140f, -720f);
                Vector2 dir = (targetPad - skyOrigin).SafeNormalize(Vector2.UnitY);

                int dmg = Pinpoint
                    ? Math.Max(1, (int)(Projectile.damage * 1.12f))
                    : Math.Max(1, (int)(Projectile.damage * 0.96f));

                Projectile.NewProjectile(Projectile.GetSource_FromThis(), skyOrigin, dir * 24f,
                    ModContent.ProjectileType<OrdnanceMacroShellProj>(),
                    dmg, Projectile.knockBack, Projectile.owner, targetPad.X, targetPad.Y);

                BattleEffects.Play("Missile", skyOrigin, 0.62f, -0.34f + idx * 0.04f, 4);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        float fade = Projectile.timeLeft < 24 ? Projectile.timeLeft / 24f : 1f;
        Vector2 pad = Projectile.Center - Vector2.UnitY * 2f;
        float halfW = Pinpoint ? 60f : 194f;

        EngineEffects.GroundBrackets(pad, halfW, 22f, OrdnanceArt.HazardYellow * (0.90f * fade), 3f);
        BattleEffects.Line(pad - Vector2.UnitX * halfW, pad + Vector2.UnitX * halfW, OrdnanceArt.HazardOrange * (0.76f * fade), 3f);

        int total = Pinpoint ? 3 : 5;
        int warnTicks = Pinpoint ? 34 : 52;
        int interval = Pinpoint ? 8 : 9;
        for (int i = 0; i < total; i++)
        {
            float offX = Pinpoint ? (i - 1) * 26f : SweepDir * (i - 2) * 86f;
            Vector2 lp = pad + new Vector2(offX, 0f);
            bool incoming = Age >= warnTicks - 14 + i * interval && Age <= warnTicks + 26 + i * interval;
            Color lc = (incoming ? OrdnanceArt.SolarHot : OrdnanceArt.HazardOrange) * (0.86f * fade);
            BattleEffects.Line(lp - Vector2.UnitY * (incoming ? 24f : 12f), lp + Vector2.UnitY * 2f, lc, incoming ? 3f : 2f);
            if (incoming)
                BattleEffects.Ring(lp - Vector2.UnitY * 6f, 18f, lc, 2f, 14);
        }

        if (Pinpoint)
            BattleEffects.Sight(pad - Vector2.UnitY * 24f, MathHelper.Lerp(54f, 18f, Math.Clamp(Age / 34f, 0f, 1f)), OrdnanceArt.SolarHot * fade, Age * 0.08f);
        return false;
    }
}

public sealed class OrdnanceMacroShellProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/SupportRocket";

    public override void SetStaticDefaults()
    {
        BattleEffects.History(Type, 12);
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 900;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 90;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ArmorPenetration = 54;
    }

    public override void AI()
    {
        Vector2 target = new(Projectile.ai[0], Projectile.ai[1]);
        Projectile.rotation = Projectile.velocity.ToRotation();
        Projectile.localAI[0]++;

        // Trigger authoritative impact once crossing target elevation (safe against roofs/terrain, never edits tiles)
        if (Projectile.Center.Y >= target.Y - 12f || Projectile.Center.DistanceSQ(target) < 26f * 26f)
        {
            Projectile.Center = target;
            Projectile.Kill();
            return;
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, 1.1f, 0.56f, 0.18f);
            if (Projectile.localAI[0] % (BattleEffects.Reduced ? 3 : 1) == 0)
            {
                EngineEffects.SpawnSmoke(Projectile.Center - Projectile.velocity * 0.6f, 1, 4f, 0.8f,
                    new Color(38, 38, 46), OrdnanceArt.HazardOrange, 9f, 24);
            }
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner != Main.myPlayer) return;
        Projectile.NewProjectile(Projectile.GetSource_Death(), Projectile.Center, Vector2.Zero,
            ModContent.ProjectileType<OrdnanceBlastProj>(),
            Projectile.damage, Projectile.knockBack, Projectile.owner,
            (float)OrdnanceBlastKind.OrbitalMacro, 146f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitY);
        Vector2 back = Projectile.Center - dir * 32f;
        Vector2 tip = Projectile.Center + dir * 14f;

        // Fiery atmospheric re-entry streak + heavy obsidian-gold warhead shell
        if (!BattleEffects.Reduced)
            ArsenalFx.PixelLine(back - dir * 24f, tip, new Color(255, 138, 48, 0) * (0.35f * BattleEffects.Flash), 18f);
        ArsenalFx.PixelLine(back, tip, OrdnanceArt.InkDark, 14f);
        ArsenalFx.PixelLine(back, tip, OrdnanceArt.SolarDeep, 10f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 10f, tip, OrdnanceArt.SolarMid, 6f);
        ArsenalFx.PixelRect(tip, 6f, 6f, 0f, OrdnanceArt.SolarHot);
        return false;
    }
}

// =============================================================================
// SEALWEAPON92: Staged 4-Beat Orbital Lance & Scissoring Twin Lances
// =============================================================================

/// <summary>
/// ai[0]: 0 = 4-Beat Single Orbital Lance Convergence (±68px column),
///        1 = Scissoring Twin Orbital Lances (±196px inward sweep -> center convergence collar blast).
/// </summary>
public sealed class OrdnanceOrbitalLanceProj : ModProjectile
{
    private const float SingleHalfW = 68f;
    private const float ScissorStartOffset = 196f;
    private const float ScissorHalfW = 28f;
    private const float ColumnSkyHeight = 980f;

    public override string Texture => "Warhammer40kMod/Content/Items/Support/OrbitalTargeter";

    private bool Scissor => Projectile.ai[0] > 0.5f;
    private int Age => (int)Projectile.ai[1];

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1500;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 160;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 9;
        Projectile.ArmorPenetration = 64;
    }

    public override bool ShouldUpdatePosition() => false;

    private float ScissorOffsetX()
    {
        float t = Math.Clamp((Age - 48f) / 48f, 0f, 1f);
        return MathHelper.Lerp(ScissorStartOffset, 0f, t);
    }

    private float ComputeDeckY()
    {
        float zoomY = MathF.Max(0.5f, Main.GameViewMatrix.Zoom.Y);
        float halfH = Main.screenHeight * 0.5f / zoomY;
        float viewTop = Main.screenPosition.Y + Main.screenHeight * 0.5f - halfH;
        float minSky = Projectile.Center.Y - ColumnSkyHeight + 60f;
        float maxDeck = Projectile.Center.Y - 170f;
        return MathHelper.Clamp(viewTop + 56f, minSky, MathF.Max(minSky, maxDeck));
    }

    public override void AI()
    {
        Projectile.ai[1]++;
        int age = Age;
        Vector2 pad = Projectile.Center;

        if (!Scissor)
        {
            // Beat 1: Warning (1..45) -> Beat 2: Rift & Charge (46..70) -> Beat 3: Strike (71..116) -> Beat 4: Collapse (117..152)
            if (age == 20 || age == 38)
                BattleEffects.Play("Alarm", pad, 0.58f, age == 38 ? 0.14f : 0f, 2);
            if (age == 48)
                BattleEffects.Play("Overload", pad, 0.68f, -0.26f, 2);
            if (age == 58)
                BattleEffects.Play("Strike", pad, 0.90f, -0.04f, 2);

            if (age is >= 46 and < 71 && !Main.dedServ)
            {
                float c = (age - 46f) / 25f;
                EngineEffects.PulseAmbient(pad, new Color(32, 74, 124), 0.08f + 0.08f * c, 1750f, 3, 0.91f);
                if (age % 2 == 0)
                {
                    float sx = Main.rand.NextFloat(-SingleHalfW, SingleHalfW);
                    BattleEffects.Sparks(pad + new Vector2(sx, -4f), DustID.Electric, 2, 2.0f, 1.15f, new Vector2(-sx * 0.04f, -3.4f));
                }
            }

            if (age == 71)
            {
                if (!Main.dedServ)
                {
                    BattleEffects.Play("Hammer", pad, 0.90f, -0.34f, 2);
                    BattleEffects.Play("Burst", pad, 0.84f, -0.26f, 2);
                    BattleEffects.Kick(pad, 9.6f, 1650f);
                    EngineEffects.PulseAmbient(pad, new Color(150, 232, 255), 0.22f, 1850f, 5, 0.90f);
                    EngineEffects.SpawnShockwave(pad, 20f, 195f, OrdnanceArt.CyanMid, OrdnanceArt.CyanHot, 20, grounded: true);
                    EngineEffects.SpawnShockwave(pad, 14f, 140f, OrdnanceArt.CyanDeep, OrdnanceArt.CyanHot, 14, grounded: true);
                    OrdnanceUtil.EmitStaggeredDebris(pad - Vector2.UnitY * 4f, 20, 4.0f, 11.2f, OrdnanceArt.SteelDark, OrdnanceArt.CyanHot, -6.0f);
                    EngineEffects.SpawnSmoke(pad - Vector2.UnitY * 8f, 12, SingleHalfW, 2.3f, new Color(28, 36, 52), OrdnanceArt.CyanMid, 12f, 50);
                    EngineEffects.SpawnScorch(pad, SingleHalfW + 14f, OrdnanceArt.CyanMid, 260);
                }
                if (Projectile.owner == Main.myPlayer)
                {
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), pad, Vector2.Zero,
                        ModContent.ProjectileType<OrdnanceBlastProj>(),
                        Math.Max(1, (int)(Projectile.damage * 0.88f)), Projectile.knockBack,
                        Projectile.owner, (float)OrdnanceBlastKind.PlasmaSiege, 185f);
                }
            }

            if (age is >= 71 and < 117 && !Main.dedServ)
            {
                Lighting.AddLight(pad - Vector2.UnitY * 40f, 0.44f * BattleEffects.Flash, 0.95f * BattleEffects.Flash, 1.35f * BattleEffects.Flash);
                if (age > 71 && (age - 71) % 12 == 0)
                {
                    BattleEffects.Kick(pad, 4.2f, 1250f);
                    EngineEffects.SpawnShockwave(pad, 18f, 152f, OrdnanceArt.CyanDeep * 0.85f, OrdnanceArt.CyanHot, 14, grounded: true);
                    OrdnanceUtil.EmitStaggeredDebris(pad - Vector2.UnitY * 4f, 7, 3.0f, 7.6f, OrdnanceArt.SteelMid, OrdnanceArt.CyanMid, -4.6f);
                }
            }

            if (age >= 152) Projectile.Kill();
            return;
        }

        // RMB Scissoring Twin Lances: Warn (1..48) -> Sweep (49..96) -> Center Clash (96) -> Fade (97..126)
        if (age == 18 || age == 36)
            BattleEffects.Play("Alarm", pad, 0.56f, 0.14f, 2);
        if (age == 48)
        {
            BattleEffects.Play("Strike", pad, 0.86f, 0.08f, 2);
            BattleEffects.Kick(pad, 5.2f, 1300f);
        }

        if (age is >= 49 and < 96 && !Main.dedServ)
        {
            float off = ScissorOffsetX();
            if (age % 6 == 0)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector2 gp = pad + new Vector2(s * off, -2f);
                    OrdnanceUtil.EmitStaggeredDebris(gp, 4, 2.2f, 6.4f, OrdnanceArt.SteelDark, OrdnanceArt.CyanMid, -3.8f);
                    EngineEffects.SpawnScorch(gp, 24f, OrdnanceArt.CyanMid, 140);
                }
            }
        }

        if (age == 96)
        {
            if (Projectile.owner == Main.myPlayer)
            {
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), pad, Vector2.Zero,
                    ModContent.ProjectileType<OrdnanceBlastProj>(),
                    Math.Max(1, (int)(Projectile.damage * 1.45f)), Projectile.knockBack * 1.25f,
                    Projectile.owner, (float)OrdnanceBlastKind.PlasmaSiege, 188f);
            }
            if (!Main.dedServ)
            {
                BattleEffects.Play("Hammer", pad, 0.90f, -0.28f, 2);
                BattleEffects.Kick(pad, 8.2f, 1500f);
                EngineEffects.SpawnShockwave(pad, 16f, 190f, OrdnanceArt.CyanMid, OrdnanceArt.CyanHot, 18, grounded: true);
            }
        }

        if (age >= 126) Projectile.Kill();
    }

    public override bool? CanDamage()
    {
        if (!Scissor) return Age is >= 71 and < 117 ? null : false;
        return Age is >= 49 and <= 96 ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 pad = Projectile.Center;
        if (!Scissor)
        {
            Rectangle col = new((int)(pad.X - SingleHalfW), (int)(pad.Y - ColumnSkyHeight), (int)(SingleHalfW * 2f), (int)(ColumnSkyHeight + 24f));
            return col.Intersects(targetHitbox);
        }

        float off = ScissorOffsetX();
        Rectangle leftCol = new((int)(pad.X - off - ScissorHalfW), (int)(pad.Y - ColumnSkyHeight), (int)(ScissorHalfW * 2f), (int)(ColumnSkyHeight + 24f));
        Rectangle rightCol = new((int)(pad.X + off - ScissorHalfW), (int)(pad.Y - ColumnSkyHeight), (int)(ScissorHalfW * 2f), (int)(ColumnSkyHeight + 24f));
        return leftCol.Intersects(targetHitbox) || rightCol.Intersects(targetHitbox);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= Scissor ? 0.56f : 0.62f; // Multi-tick sustained lance damage balanced per tick
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Electrified, 240);
        target.AddBuff(BuffID.OnFire3, 240);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || Age < 1) return false;
        Vector2 pad = Projectile.Center - Vector2.UnitY * 2f;
        float deckY = ComputeDeckY();
        int age = Age;

        if (!Scissor)
        {
            if (age < 71)
            {
                float prog = age / 71f;
                bool charging = age >= 46;
                float cT = charging ? (age - 46f) / 25f : 0f;
                Color rail = charging ? Color.Lerp(OrdnanceArt.HazardOrange, OrdnanceArt.CyanMid, cT * 0.7f) : OrdnanceArt.HazardOrange;
                OrdnanceArt.DrawHazardCorridor(pad, SingleHalfW, deckY, prog, rail, OrdnanceArt.BrassBright, age);

                if (charging)
                {
                    OrdnanceArt.DrawSkyRift(pad.X, deckY, SingleHalfW, MathF.Pow(cT, 0.8f) * 0.85f, 0.4f + 0.6f * cT, age, OrdnanceArt.CyanMid, OrdnanceArt.CyanHot);
                    float w = MathHelper.Lerp(4f, 16f, cT * cT);
                    OrdnanceArt.RectWorld(pad.X, deckY + 4f, w + 4f, pad.Y - deckY, OrdnanceArt.InkNavy * 0.6f);
                    OrdnanceArt.RectWorld(pad.X, deckY + 4f, w, pad.Y - deckY, OrdnanceArt.CyanMid * (0.85f * BattleEffects.Flash));
                    if (age >= 64)
                    {
                        float dT = (age - 64f) / 7f;
                        float ry = MathHelper.Lerp(deckY + 12f, pad.Y - 12f, dT * dT);
                        EngineEffects.GroundEllipse(new Vector2(pad.X, ry), SingleHalfW * 0.85f, 16f, OrdnanceArt.CyanHot * 0.9f, 3f, 18);
                    }
                }
                return false;
            }

            if (age < 117)
            {
                float descent = MathHelper.Clamp((age - 70f) / 3f, 0.4f, 1f);
                float botY = MathHelper.Lerp(deckY + 48f, pad.Y, descent);
                OrdnanceArt.DrawSkyRift(pad.X, deckY, SingleHalfW, 1f, 1f, age, OrdnanceArt.CyanMid, OrdnanceArt.CyanHot);
                OrdnanceArt.DrawSteppedVerticalColumn(pad.X, deckY + 4f, botY, SingleHalfW, 1f, 1f, age,
                    OrdnanceArt.InkNavy, OrdnanceArt.CyanDeep, OrdnanceArt.CyanMid, OrdnanceArt.CyanHot, downwardFlow: true);

                // Crisp Mach contact crown at ground pad
                EngineEffects.GroundEllipse(pad - Vector2.UnitY * 3f, SingleHalfW * 1.15f, 12f, OrdnanceArt.CyanMid * 0.9f, 3f, 20);
                EngineEffects.GroundEllipse(pad - Vector2.UnitY * 3f, SingleHalfW * 0.58f, 6f, OrdnanceArt.CyanHot * 0.85f, 2f, 16);
                return false;
            }

            // Beat 4: Collapse & sealing rift
            float collapse = MathHelper.Clamp(1f - (age - 117f) / 20f, 0f, 1f);
            float riftFade = MathHelper.Clamp(1f - (age - 117f) / 34f, 0f, 1f);
            if (riftFade > 0.04f)
                OrdnanceArt.DrawSkyRift(pad.X, deckY, SingleHalfW, 0.2f + 0.8f * riftFade, riftFade, age, OrdnanceArt.CyanMid, OrdnanceArt.CyanHot);
            if (collapse > 0.04f)
                OrdnanceArt.DrawSteppedVerticalColumn(pad.X, deckY + 4f, pad.Y, SingleHalfW, collapse * collapse, collapse, age,
                    OrdnanceArt.InkNavy, OrdnanceArt.CyanDeep, OrdnanceArt.CyanMid, OrdnanceArt.CyanHot, downwardFlow: true);
            return false;
        }

        // RMB Scissoring Twin Lances draw
        if (age < 49)
        {
            float prog = age / 49f;
            EngineEffects.GroundBrackets(pad, ScissorStartOffset + 16f, 24f, OrdnanceArt.CyanMid * 0.85f, 3f);
            BattleEffects.Line(pad - Vector2.UnitX * ScissorStartOffset, pad + Vector2.UnitX * ScissorStartOffset, OrdnanceArt.HazardOrange * 0.72f, 3f);
            BattleEffects.Sight(pad - Vector2.UnitY * 26f, MathHelper.Lerp(54f, 22f, prog), OrdnanceArt.CyanHot, age * 0.08f);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 edge = pad + new Vector2(s * ScissorStartOffset, 0f);
                BattleEffects.Line(edge, new Vector2(edge.X, deckY), OrdnanceArt.CyanMid * (0.45f + 0.45f * prog), 2f);
            }
            return false;
        }

        float fade = age <= 96 ? 1f : MathHelper.Clamp(1f - (age - 96f) / 28f, 0f, 1f);
        if (fade <= 0.03f) return false;
        float offX = ScissorOffsetX();
        for (int s = -1; s <= 1; s += 2)
        {
            float cx = pad.X + s * offX;
            OrdnanceArt.DrawSkyRift(cx, deckY, ScissorHalfW * 1.1f, fade, fade, age, OrdnanceArt.CyanMid, OrdnanceArt.CyanHot);
            OrdnanceArt.DrawSteppedVerticalColumn(cx, deckY + 4f, pad.Y, ScissorHalfW, fade, fade, age,
                OrdnanceArt.InkNavy, OrdnanceArt.CyanDeep, OrdnanceArt.CyanMid, OrdnanceArt.CyanHot, downwardFlow: true);
        }
        return false;
    }
}

// =============================================================================
// SEALWEAPON93: 4-Stage Delayed Cyclonic Superweapon & Solar Lance Spear
// =============================================================================

/// <summary>
/// ai[0]: 0 = Full 4-Stage Cyclonic Exterminatus, 1 = RMB Emergency Overdrive (82% footprint, instant ignition)
/// ai[1]: age counter (Stage 1: 1..66 Anchor Warning, Stage 2: 67..104 Atmospheric Bore,
///        Stage 3: 105..160 Staggered Solar-Obsidian Eruption Pillars, Stage 4: 161..220 Cooling Ember Field)
/// </summary>
public sealed class OrdnanceCyclonicProj : ModProjectile
{
    private const float CoreHalfW = 74f;
    private const float InnerWingOffset = 92f;
    private const float OuterWingOffset = 166f;
    private const float PillarSkyHeight = 860f;

    public override string Texture => "Warhammer40kMod/Content/Items/Support/OrbitalTargeter";

    private bool Overdrive => Projectile.ai[0] > 0.5f;
    private int Age => (int)Projectile.ai[1];

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 230;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
        Projectile.ArmorPenetration = 80;
    }

    public override bool ShouldUpdatePosition() => false;

    private float ComputeDeckY()
    {
        float zoomY = MathF.Max(0.5f, Main.GameViewMatrix.Zoom.Y);
        float halfH = Main.screenHeight * 0.5f / zoomY;
        float viewTop = Main.screenPosition.Y + Main.screenHeight * 0.5f - halfH;
        float minSky = Projectile.Center.Y - PillarSkyHeight + 60f;
        float maxDeck = Projectile.Center.Y - 175f;
        return MathHelper.Clamp(viewTop + 52f, minSky, MathF.Max(minSky, maxDeck));
    }

    public override void AI()
    {
        Projectile.ai[1]++;
        int age = Age;
        Vector2 pad = Projectile.Center;

        // Stage 1: Telemetry Anchor & Escalating Klaxons (1..66)
        if (age == 22 || age == 44 || age == 60)
        {
            float pitch = age == 60 ? 0.22f : age == 44 ? 0.08f : -0.04f;
            BattleEffects.Play("Alarm", pad, 0.68f, pitch, 2);
        }

        // Stage 2: Atmospheric Breach & Core Bore (67..104)
        if (age == 67)
        {
            BattleEffects.Play("Overload", pad, 0.78f, -0.28f, 2);
            BattleEffects.Play("Rift", pad, 0.74f, -0.22f, 2);
        }
        if (age == 86)
            BattleEffects.Play("Strike", pad, 0.94f, -0.14f, 2);

        if (age is >= 67 and <= 104 && !Main.dedServ)
        {
            float boreT = (age - 67f) / 37f;
            EngineEffects.PulseAmbient(pad, new Color(118, 42, 24), 0.08f + 0.10f * boreT, 1950f, 3, 0.91f);
            if (age % 2 == 0)
            {
                float sx = Main.rand.NextFloat(-160f, 160f);
                BattleEffects.Sparks(pad + new Vector2(sx, -4f), DustID.Torch, 2, 2.2f, 1.25f, new Vector2(-sx * 0.05f, -3.6f));
            }
            if (age == 98) BattleEffects.Kick(pad, 3.8f, 1450f);
        }

        // Stage 3: Staggered Cyclonic Eruption Pillars (105 -> Center, 115 -> Inner Wings, 126 -> Outer Crown)
        if (age == 105)
        {
            SpawnPillarBlast(pad, 1.28f, Overdrive ? 148f : 178f);
            if (!Main.dedServ)
            {
                BattleEffects.Play("Toll", pad, 0.92f, -0.32f, 2);
                EngineEffects.SpawnShockwave(pad, 24f, Overdrive ? 195f : 240f, OrdnanceArt.SolarMid, OrdnanceArt.SolarHot, 22, grounded: true);
                EngineEffects.PulseAmbient(pad, new Color(255, 192, 92), 0.24f, 2000f, 6, 0.90f);
            }
        }
        else if (age == 115)
        {
            for (int s = -1; s <= 1; s += 2)
                SpawnPillarBlast(pad + new Vector2(s * InnerWingOffset, 0f), 0.88f, 124f);
        }
        else if (age == 126 && !Overdrive)
        {
            for (int s = -1; s <= 1; s += 2)
                SpawnPillarBlast(pad + new Vector2(s * OuterWingOffset, 0f), 0.72f, 112f);
        }

        // Periodic eruption debris & light
        if (age is >= 105 and < 161 && !Main.dedServ)
        {
            Lighting.AddLight(pad - Vector2.UnitY * 48f, 1.35f * BattleEffects.Flash, 0.82f * BattleEffects.Flash, 0.28f * BattleEffects.Flash);
            if ((age - 105) % 14 == 0)
            {
                OrdnanceUtil.EmitStaggeredDebris(pad - Vector2.UnitY * 6f, 10, 3.6f, 9.6f, OrdnanceArt.InkCrimson, OrdnanceArt.SolarMid, -5.8f);
                EngineEffects.SpawnSmoke(pad - Vector2.UnitY * 10f, 6, 120f, 2.2f, new Color(36, 26, 28), OrdnanceArt.SolarMid, 12f, 44);
            }
        }

        // Stage 4: Cooling Ember Field (161..220)
        if (age is >= 161 and < 220 && !Main.dedServ && age % 5 == 0)
        {
            float cool = 1f - (age - 161f) / 59f;
            Lighting.AddLight(pad - Vector2.UnitY * 16f, 0.75f * cool, 0.36f * cool, 0.14f * cool);
            Vector2 emberPt = pad + new Vector2(Main.rand.NextFloat(-140f, 140f), -4f);
            BattleEffects.Sparks(emberPt, DustID.Torch, 1, 1.4f, 1.0f, -Vector2.UnitY * 2.8f);
        }

        if (age >= 220) Projectile.Kill();
    }

    private void SpawnPillarBlast(Vector2 at, float dmgMult, float radius)
    {
        if (Projectile.owner != Main.myPlayer) return;
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), at, Vector2.Zero,
            ModContent.ProjectileType<OrdnanceBlastProj>(),
            Math.Max(1, (int)(Projectile.damage * dmgMult)), Projectile.knockBack,
            Projectile.owner, (float)OrdnanceBlastKind.CyclonicPillar, radius);
    }

    public override bool? CanDamage() => Age is >= 105 and < 205 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 pad = Projectile.Center;
        int age = Age;
        if (age >= 161)
        {
            // Stage 4: Gentle low-profile thermal crater burn along ground pad
            float hw = Overdrive ? 124f : 168f;
            Rectangle floor = new((int)(pad.X - hw), (int)(pad.Y - 42f), (int)(hw * 2f), 48);
            return floor.Intersects(targetHitbox);
        }

        // Stage 3: Active solar eruption pillars
        Rectangle center = new((int)(pad.X - CoreHalfW), (int)(pad.Y - PillarSkyHeight), (int)(CoreHalfW * 2f), (int)(PillarSkyHeight + 24f));
        if (center.Intersects(targetHitbox)) return true;

        if (age >= 115)
        {
            float w = 44f;
            Rectangle l = new((int)(pad.X - InnerWingOffset - w), (int)(pad.Y - PillarSkyHeight * 0.75f), (int)(w * 2f), (int)(PillarSkyHeight * 0.75f + 20f));
            Rectangle r = new((int)(pad.X + InnerWingOffset - w), (int)(pad.Y - PillarSkyHeight * 0.75f), (int)(w * 2f), (int)(PillarSkyHeight * 0.75f + 20f));
            if (l.Intersects(targetHitbox) || r.Intersects(targetHitbox)) return true;
        }

        if (age >= 126 && !Overdrive)
        {
            float w = 34f;
            Rectangle l = new((int)(pad.X - OuterWingOffset - w), (int)(pad.Y - PillarSkyHeight * 0.55f), (int)(w * 2f), (int)(PillarSkyHeight * 0.55f + 20f));
            Rectangle r = new((int)(pad.X + OuterWingOffset - w), (int)(pad.Y - PillarSkyHeight * 0.55f), (int)(w * 2f), (int)(PillarSkyHeight * 0.55f + 20f));
            if (l.Intersects(targetHitbox) || r.Intersects(targetHitbox)) return true;
        }
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Age >= 161) modifiers.SourceDamage *= 0.22f; // Gentle residual cooling embers
        else modifiers.SourceDamage *= 0.52f;            // Sustained pillar tick damage
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.OnFire3, 300);
        target.AddBuff(BuffID.Ichor, 180);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || Age < 1) return false;
        Vector2 pad = Projectile.Center - Vector2.UnitY * 2f;
        float deckY = ComputeDeckY();
        int age = Age;
        float perimHalf = Overdrive ? 136f : 184f;

        // Stage 1 & 2: Embedded Cyclonic Beacon Pod + Escalating Warning Perimeter + Bore Lance
        if (age < 105)
        {
            float warnProg = Math.Clamp(age / 104f, 0f, 1f);
            bool boring = age >= 67;
            float boreT = boring ? (age - 67f) / 37f : 0f;

            // Ground warning perimeter & inner distance ticks
            Color railCol = boring ? Color.Lerp(OrdnanceArt.HotCrimson, OrdnanceArt.SolarMid, boreT) : OrdnanceArt.HotCrimson;
            EngineEffects.GroundBrackets(pad, perimHalf, 30f, OrdnanceArt.BrassBright * 0.94f, 3f);
            BattleEffects.Line(pad - Vector2.UnitX * perimHalf, pad + Vector2.UnitX * perimHalf, railCol * 0.85f, 4f);
            BattleEffects.Sight(pad - Vector2.UnitY * 26f, MathHelper.Lerp(92f, 26f, warnProg), OrdnanceArt.SolarMid, age * 0.07f);

            // Distance markers at inner/outer wing positions
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 iw = pad + new Vector2(s * InnerWingOffset, 0f);
                BattleEffects.Line(iw - Vector2.UnitY * 14f, iw + Vector2.UnitY * 2f, OrdnanceArt.SolarMid * 0.8f, 2f);
                if (!Overdrive)
                {
                    Vector2 ow = pad + new Vector2(s * OuterWingOffset, 0f);
                    BattleEffects.Line(ow - Vector2.UnitY * 10f, ow + Vector2.UnitY * 2f, OrdnanceArt.HotCrimson * 0.7f, 2f);
                }
            }

            // Anchored Cyclonic Beacon Pod chassis (obsidian, gold & pulsing solar core)
            Vector2 pod = pad - Vector2.UnitY * 14f;
            ArsenalFx.PixelRect(pod, 18f, 28f, 0f, OrdnanceArt.InkDark);
            ArsenalFx.PixelRect(pod, 14f, 24f, 0f, OrdnanceArt.BrassDark);
            ArsenalFx.PixelRect(pod, 10f, 18f, 0f, OrdnanceArt.InkCrimson);
            float pulse = 0.65f + 0.35f * MathF.Sin(age * (boring ? 0.55f : 0.25f));
            ArsenalFx.PixelRect(pod, 8f, 10f, 0f, OrdnanceArt.SolarMid * pulse);
            ArsenalFx.PixelRect(pod, 4f, 6f, 0f, OrdnanceArt.SolarHot * pulse);

            // Stage 2: Crimson-Gold Atmospheric Breach & Bore-Lance drilling into the beacon
            if (boring)
            {
                OrdnanceArt.DrawSkyRift(pad.X, deckY, CoreHalfW * 1.15f, MathF.Pow(boreT, 0.78f), 0.45f + 0.55f * boreT,
                    age, OrdnanceArt.SolarMid, OrdnanceArt.SolarHot);
                float shaftW = MathHelper.Lerp(6f, 22f, boreT * boreT);
                OrdnanceArt.RectWorld(pad.X, deckY + 4f, shaftW + 6f, pad.Y - deckY, OrdnanceArt.InkCrimson * 0.70f);
                OrdnanceArt.RectWorld(pad.X, deckY + 4f, shaftW, pad.Y - deckY, OrdnanceArt.SolarMid * (0.86f * BattleEffects.Flash));
                OrdnanceArt.RectWorld(pad.X, deckY + 4f, MathF.Max(2f, shaftW * 0.38f), pad.Y - deckY, OrdnanceArt.SolarHot * 0.90f);
            }
            return false;
        }

        // Stage 3: Staggered Rising Solar-Obsidian Cyclonic Pillars (105..160)
        if (age < 161)
        {
            float mainFade = age > 142 ? MathHelper.Clamp((161f - age) / 19f, 0f, 1f) : 1f;
            OrdnanceArt.DrawSkyRift(pad.X, deckY, CoreHalfW * 1.25f, mainFade, mainFade, age, OrdnanceArt.SolarMid, OrdnanceArt.SolarHot);

            // Center main solar eruption column (rising upward flow!)
            float centerRise = MathHelper.Clamp((age - 104f) / 6f, 0.3f, 1f);
            float centerTop = MathHelper.Lerp(pad.Y - 120f, deckY + 4f, centerRise);
            OrdnanceArt.DrawSteppedVerticalColumn(pad.X, centerTop, pad.Y, CoreHalfW, mainFade, mainFade, age,
                OrdnanceArt.InkCrimson, OrdnanceArt.SolarDeep, OrdnanceArt.SolarMid, OrdnanceArt.SolarHot, downwardFlow: false);

            // Inner wing pillars (staggered at age 115)
            if (age >= 115)
            {
                float wingFade = age > 144 ? MathHelper.Clamp((161f - age) / 17f, 0f, 1f) : MathHelper.Clamp((age - 114f) / 5f, 0.35f, 1f);
                float wingTop = MathHelper.Lerp(pad.Y - 80f, deckY + 110f, wingFade);
                for (int s = -1; s <= 1; s += 2)
                {
                    OrdnanceArt.DrawSteppedVerticalColumn(pad.X + s * InnerWingOffset, wingTop, pad.Y, 40f, wingFade, wingFade * 0.92f, age + s * 7,
                        OrdnanceArt.InkCrimson, OrdnanceArt.SolarDeep, OrdnanceArt.SolarMid, OrdnanceArt.SolarHot, downwardFlow: false);
                }
            }

            // Outer crown pillars (staggered at age 126, full mode only)
            if (age >= 126 && !Overdrive)
            {
                float crownFade = age > 146 ? MathHelper.Clamp((161f - age) / 15f, 0f, 1f) : MathHelper.Clamp((age - 125f) / 5f, 0.35f, 1f);
                float crownTop = MathHelper.Lerp(pad.Y - 60f, deckY + 210f, crownFade);
                for (int s = -1; s <= 1; s += 2)
                {
                    OrdnanceArt.DrawSteppedVerticalColumn(pad.X + s * OuterWingOffset, crownTop, pad.Y, 30f, crownFade, crownFade * 0.85f, age + s * 13,
                        OrdnanceArt.InkCrimson, OrdnanceArt.HotCrimson, OrdnanceArt.SolarMid, OrdnanceArt.SolarHot, downwardFlow: false);
                }
            }

            // Crisp grounded Mach crown across active footprint
            EngineEffects.GroundEllipse(pad - Vector2.UnitY * 4f, perimHalf * 0.96f, 16f, OrdnanceArt.SolarMid * (0.88f * mainFade), 3f, 24);
            EngineEffects.GroundEllipse(pad - Vector2.UnitY * 4f, CoreHalfW * 0.82f, 9f, OrdnanceArt.SolarHot * (0.84f * mainFade), 2f, 18);
            return false;
        }

        // Stage 4: Cooling Solar Ember Field (161..220)
        float coolT = MathHelper.Clamp(1f - (age - 161f) / 59f, 0f, 1f);
        if (coolT > 0.04f)
        {
            float bedW = perimHalf * 2f * (0.72f + 0.28f * coolT);
            OrdnanceArt.RectWorld(pad.X, pad.Y - 5f, bedW + 8f, 6f, OrdnanceArt.InkCrimson * (0.72f * coolT));
            OrdnanceArt.RectWorld(pad.X, pad.Y - 3f, bedW * 0.82f, 3f, OrdnanceArt.SolarMid * (0.82f * coolT * BattleEffects.Flash));
            if (coolT > 0.45f)
                OrdnanceArt.DrawSkyRift(pad.X, deckY, CoreHalfW * 0.9f, (coolT - 0.45f) / 0.55f, coolT * 0.7f, age, OrdnanceArt.SolarDeep, OrdnanceArt.SolarMid);
        }
        return false;
    }
}

/// <summary>
/// SealWeapon93 RMB Delayed Solar Lance Spear: impales target or terrain, flashes a 32-tick warning ring,
/// then erupts in a compact cyclonic solar pillar burst.
/// </summary>
public sealed class OrdnanceSolarSpearProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/GaussBeamProjectile";

    private bool Anchored => Projectile.ai[0] > 0.5f;
    private int HostNpc => (int)Projectile.ai[1] - 1;

    public override void SetStaticDefaults() => BattleEffects.History(Type, 10);

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 18;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 100;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 65;
    }

    public override bool? CanDamage() => !Anchored ? null : false;

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Anchored) return;
        Projectile.ai[0] = 1f;
        Projectile.ai[1] = target.whoAmI + 1;
        Projectile.velocity = Vector2.Zero;
        Projectile.tileCollide = false;
        Projectile.timeLeft = 32;
        Projectile.netUpdate = true;
        BattleEffects.Play("Lock", target.Center, 0.64f, 0.22f, 2);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Anchored) return false;
        Projectile.ai[0] = 1f;
        Projectile.ai[1] = 0f;
        Projectile.velocity = Vector2.Zero;
        Projectile.tileCollide = false;
        Projectile.timeLeft = 32;
        Projectile.netUpdate = true;
        BattleEffects.Play("Lock", Projectile.Center, 0.60f, 0.16f, 2);
        return false;
    }

    public override void AI()
    {
        if (!Anchored)
        {
            Projectile.rotation = Projectile.velocity.ToRotation();
            if (!Main.dedServ)
                Lighting.AddLight(Projectile.Center, 1.0f, 0.65f, 0.22f);
            return;
        }

        int idx = HostNpc;
        if (idx >= 0 && idx < Main.maxNPCs && Main.npc[idx].active && !Main.npc[idx].friendly && Main.npc[idx].life > 0)
        {
            Projectile.Center = Main.npc[idx].Center;
        }
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, 1.15f * BattleEffects.Flash, 0.72f * BattleEffects.Flash, 0.25f * BattleEffects.Flash);
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner != Main.myPlayer) return;
        Projectile.NewProjectile(Projectile.GetSource_Death(), Projectile.Center, Vector2.Zero,
            ModContent.ProjectileType<OrdnanceBlastProj>(),
            Math.Max(1, (int)(Projectile.damage * 1.25f)), Projectile.knockBack * 1.2f,
            Projectile.owner, (float)OrdnanceBlastKind.CyclonicPillar, 134f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 dir = Projectile.rotation.ToRotationVector2();
        Vector2 back = Projectile.Center - dir * 24f;
        Vector2 tip = Projectile.Center + dir * 16f;

        ArsenalFx.PixelLine(back, tip, OrdnanceArt.InkCrimson, 10f);
        ArsenalFx.PixelLine(back, tip, OrdnanceArt.SolarDeep, 6f);
        ArsenalFx.PixelLine(Projectile.Center - dir * 8f, tip, OrdnanceArt.SolarHot, 2f);

        if (Anchored)
        {
            float prog = 1f - Math.Clamp(Projectile.timeLeft / 32f, 0f, 1f);
            float r = MathHelper.Lerp(56f, 14f, prog);
            BattleEffects.Ring(Projectile.Center, r, OrdnanceArt.SolarMid * (0.9f * BattleEffects.Flash), 3f, 16, prog * 3.5f);
            BattleEffects.Ring(Projectile.Center, r * 0.52f, OrdnanceArt.SolarHot * (0.85f * BattleEffects.Flash), 2f, 12);
        }
        return false;
    }
}
