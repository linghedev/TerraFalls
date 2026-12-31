using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

internal static class ApothecaryDrawUtil
{
    internal static Vector2 Snap2(Vector2 worldPos) =>
        new(MathF.Floor(worldPos.X * 0.5f) * 2f, MathF.Floor(worldPos.Y * 0.5f) * 2f);

    internal static void PixelRect(Vector2 worldCenter, int w, int h, Color color, float rot = 0f)
    {
        if (w <= 0 || h <= 0 || color.A == 0)
            return;
        Vector2 pos = Snap2(worldCenter) - Main.screenPosition;
        Main.EntitySpriteDraw(
            TextureAssets.MagicPixel.Value,
            pos,
            new Rectangle(0, 0, 1, 1),
            color,
            rot,
            new Vector2(0.5f, 0.5f),
            new Vector2(w, h),
            SpriteEffects.None,
            0);
    }

    internal static void OutlinedBox(Vector2 worldCenter, int w, int h, Color fill, Color outline, float rot = 0f)
    {
        PixelRect(worldCenter, w + 4, h + 4, outline, rot);
        PixelRect(worldCenter, w, h, fill, rot);
    }
}

/// <summary>
/// Gene Therapy bio-shock ring emitted by Gene Overstim or Belisarian Furnace.
/// </summary>
public sealed class ApothecaryBioPulse : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    public override void SetDefaults()
    {
        Projectile.width = 160;
        Projectile.height = 160;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Generic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 18;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 20;
    }

    public override void AI()
    {
        Projectile.velocity = Vector2.Zero;
        if (!Main.dedServ && Projectile.timeLeft == 17)
        {
            BattleEffects.Play("Wave", Projectile.Center, 0.66f, 0.14f, 2);
            BattleEffects.Burst(Projectile.Center, ApothecaryCatalog.GeneTint, 12, 4.8f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float t = 1f - Projectile.timeLeft / 18f;
        float radius = MathHelper.Lerp(18f, 96f, MathF.Sqrt(t));
        float alpha = (1f - t) * MathHelper.Lerp(0.7f, 1f, BattleEffects.Flash);
        BattleEffects.Ring(Projectile.Center, radius + 2f, ApothecaryCatalog.InkDark * (alpha * 0.85f), 6f, 20);
        BattleEffects.Ring(Projectile.Center, radius, ApothecaryCatalog.GeneTint * alpha, 4f, 20);
        BattleEffects.Ring(Projectile.Center, Math.Max(4f, radius - 3f), ApothecaryCatalog.GoldHot * (alpha * 0.75f), 2f, 20);
        return false;
    }
}

/// <summary>
/// Melee Augment aimed kinetic shock-crescent wave (does not alter player movement).
/// </summary>
public sealed class ApothecaryCleaveArc : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    public override void SetStaticDefaults()
    {
        BattleEffects.History(Type, 6);
    }

    public override void SetDefaults()
    {
        Projectile.width = 40;
        Projectile.height = 40;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 3;
        Projectile.timeLeft = 24;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        Projectile.velocity *= 0.965f;
        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, 0.72f, 0.45f, 0.14f);
            if (Main.GameUpdateCount % (BattleEffects.Reduced ? 4 : 2) == 0)
                BattleEffects.Sparks(Projectile.Center, DustID.GoldFlame, 1, 1.8f, 0.9f, -Projectile.velocity * 0.12f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (target.active && target.type != NPCID.TargetDummy)
            target.AddBuff(ModContent.BuffType<ApothecarySunderedDebuff>(), 240);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float alpha = Math.Min(1f, Projectile.timeLeft / 8f);
        float rot = Projectile.rotation;
        Vector2 c = Projectile.Center;
        float radius = 22f;
        // 3-value bold dark-outlined pixel crescent
        for (int i = -3; i <= 3; i++)
        {
            float a = rot + i * 0.24f;
            float edge = 1f - MathF.Abs(i) * 0.16f;
            Vector2 pt = c + a.ToRotationVector2() * radius;
            ApothecaryDrawUtil.PixelRect(pt, 10, (int)(12 * edge), ApothecaryCatalog.InkDark * alpha, a);
            ApothecaryDrawUtil.PixelRect(pt, 6, (int)(8 * edge), ApothecaryCatalog.MeleeTint * alpha, a);
            if (Math.Abs(i) <= 1)
                ApothecaryDrawUtil.PixelRect(pt + a.ToRotationVector2() * 2f, 4, 6, ApothecaryCatalog.GoldHot * alpha, a);
        }
        return false;
    }
}

/// <summary>
/// Pilot Implant MIU Auspex Arc Bolt — chains to nearby foes and applies Auspex Lock.
/// </summary>
public sealed class ApothecaryArcBolt : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    public override void SetStaticDefaults()
    {
        BattleEffects.History(Type, 8);
    }

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 3;
        Projectile.timeLeft = 65;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 25;
        Projectile.extraUpdates = 1;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, 0.24f, 0.68f, 0.85f);
            if (Main.GameUpdateCount % (BattleEffects.Reduced ? 5 : 2) == 0)
                BattleEffects.Sparks(Projectile.Center, DustID.Electric, 1, 1.4f, 0.85f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (target.active && target.type != NPCID.TargetDummy)
            target.AddBuff(ModContent.BuffType<ApothecaryAuspexDebuff>(), 300);

        // Chain toward nearest unhit enemy within 260px
        if (Projectile.penetrate > 1)
        {
            NPC best = null;
            float bestDistSq = 260f * 260f;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.whoAmI == target.whoAmI || !n.CanBeChasedBy() || n.friendly)
                    continue;
                if (Projectile.localNPCImmunity[n.whoAmI] > 0)
                    continue;
                float d = Vector2.DistanceSquared(Projectile.Center, n.Center);
                if (d < bestDistSq)
                {
                    bestDistSq = d;
                    best = n;
                }
            }
            if (best != null)
            {
                float speed = Math.Max(12f, Projectile.velocity.Length());
                Projectile.velocity = (best.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * speed;
                Projectile.netUpdate = true;
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        BattleEffects.Trail(Projectile, ApothecaryCatalog.ImplantTint, 4f);
        ApothecaryDrawUtil.OutlinedBox(Projectile.Center, 12, 6, ApothecaryCatalog.ImplantTint, ApothecaryCatalog.InkDark, Projectile.rotation);
        ApothecaryDrawUtil.PixelRect(Projectile.Center, 6, 2, Color.White, Projectile.rotation);
        return false;
    }
}

/// <summary>
/// Psychic Discipline (Pyromancy): piercing violet-gold warp lance with detonation burst.
/// </summary>
public sealed class ApothecaryPsyLance : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    public override void SetStaticDefaults()
    {
        BattleEffects.History(Type, 10);
    }

    public override void SetDefaults()
    {
        Projectile.width = 22;
        Projectile.height = 22;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = 4;
        Projectile.timeLeft = 58;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
        Projectile.extraUpdates = 1;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, 0.72f, 0.36f, 0.92f);
            if (Main.GameUpdateCount % (BattleEffects.Reduced ? 4 : 2) == 0)
                BattleEffects.Sparks(Projectile.Center, DustID.Shadowflame, 1, 1.6f, 0.95f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (target.active && target.type != NPCID.TargetDummy)
            target.AddBuff(BuffID.OnFire3, 240);
        if (!Main.dedServ)
            BattleEffects.Burst(target.Center, ApothecaryCatalog.PsyTint, 8, 4.2f);
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ)
        {
            BattleEffects.Play("Warp", Projectile.Center, 0.56f, 0.25f, 2);
            BattleEffects.Burst(Projectile.Center, ApothecaryCatalog.GoldHot, 10, 4.5f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        BattleEffects.Trail(Projectile, ApothecaryCatalog.PsyTint, 5f);
        ApothecaryDrawUtil.OutlinedBox(Projectile.Center, 18, 6, ApothecaryCatalog.PsyTint, ApothecaryCatalog.InkDark, Projectile.rotation);
        ApothecaryDrawUtil.PixelRect(Projectile.Center, 10, 2, ApothecaryCatalog.GoldHot, Projectile.rotation);
        return false;
    }
}

/// <summary>
/// Psychic Discipline expanding wave:
/// ai[0] == 1: Telekinesis Aegis Pulse (deflects/clears non-boss hostile projectiles in 140px + knocks back foes)
/// ai[0] == 3: Divination Prescience Pulse (marks all enemies in 420px with ApothecaryPrescienceDebuff)
/// </summary>
public sealed class ApothecaryPsyWave : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private bool IsDivination => (int)Projectile.ai[0] == 3;
    private float MaxRadius => IsDivination ? 400f : 152f;

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 24;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 26;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float t = 1f - Projectile.timeLeft / 24f;
        float radius = MathHelper.Lerp(24f, MaxRadius, MathF.Sqrt(t));
        Vector2 closest = targetHitbox.ClosestPointInRect(Projectile.Center);
        return Vector2.DistanceSquared(Projectile.Center, closest) <= radius * radius;
    }

    public override void AI()
    {
        Projectile.velocity = Vector2.Zero;
        float t = 1f - Projectile.timeLeft / 24f;
        float radius = MathHelper.Lerp(24f, MaxRadius, MathF.Sqrt(t));

        // Telekinesis counterplay: erase non-boss hostile projectiles inside the Aegis ring on Server/SP.
        if (!IsDivination && Main.netMode != NetmodeID.MultiplayerClient)
        {
            float rSq = radius * radius;
            foreach (Projectile p in Main.ActiveProjectiles)
            {
                if (!p.hostile || p.friendly || p.whoAmI == Projectile.whoAmI)
                    continue;
                if (p.type == ModContent.ProjectileType<ApothecaryRitualAnchor>() || p.type == ModContent.ProjectileType<ApothecaryWarpShear>())
                    continue;
                if (Vector2.DistanceSquared(Projectile.Center, p.Center) <= rSq)
                {
                    if (!Main.dedServ)
                        BattleEffects.Sparks(p.Center, DustID.Electric, 4, 2.2f, 0.9f);
                    p.Kill();
                }
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (IsDivination && target.active && target.type != NPCID.TargetDummy)
            target.AddBuff(ModContent.BuffType<ApothecaryPrescienceDebuff>(), 360);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float t = 1f - Projectile.timeLeft / 24f;
        float radius = MathHelper.Lerp(24f, MaxRadius, MathF.Sqrt(t));
        float alpha = (1f - t) * MathHelper.Lerp(0.7f, 1f, BattleEffects.Flash);
        Color accent = IsDivination ? ApothecaryCatalog.GoldHot : ApothecaryCatalog.ImplantTint;
        int edges = IsDivination ? 32 : 24;
        BattleEffects.Ring(Projectile.Center, radius + 2f, ApothecaryCatalog.InkDark * (alpha * 0.85f), 6f, edges);
        BattleEffects.Ring(Projectile.Center, radius, ApothecaryCatalog.PsyTint * alpha, 4f, edges);
        BattleEffects.Ring(Projectile.Center, Math.Max(4f, radius - 4f), accent * (alpha * 0.85f), 2f, edges);
        return false;
    }
}

/// <summary>
/// Hostile Warp Bolt fired by Psychic Awakening apparitions. ai[2] carries Awakening Serial.
/// </summary>
public sealed class ApothecaryWarpBolt : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    public override void SetStaticDefaults()
    {
        BattleEffects.History(Type, 6);
    }

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = false;
        Projectile.hostile = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
    }

    public override void AI()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            var sys = ModContent.GetInstance<ApothecarySystem>();
            if (!sys.AwakeningActive || (int)Projectile.ai[2] != sys.AwakeningSerial)
            {
                Projectile.Kill();
                return;
            }
        }
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, 0.56f, 0.24f, 0.84f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        BattleEffects.Trail(Projectile, new Color(172, 92, 245), 3f);
        ApothecaryDrawUtil.OutlinedBox(Projectile.Center, 10, 10, new Color(196, 118, 255), ApothecaryCatalog.InkDark, Projectile.rotation);
        ApothecaryDrawUtil.PixelRect(Projectile.Center, 4, 4, Color.White, Projectile.rotation);
        return false;
    }
}

/// <summary>
/// Telegraphed vertical Astral Shear hazard during Phase 2-3 of Psychic Awakening.
/// Telegraph: ticks 0..70 (no damage, clear warning brackets + contracting beam).
/// Active strike: ticks 71..96 (deals damage inside narrow column).
/// </summary>
public sealed class ApothecaryWarpShear : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int TelegraphTicks = 70;
    private const int TotalTicks = 96;
    private int Elapsed => TotalTicks - Projectile.timeLeft;
    private bool Firing => Elapsed >= TelegraphTicks;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 36;
        Projectile.height = 360;
        Projectile.friendly = false;
        Projectile.hostile = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = TotalTicks;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool CanHitPlayer(Player target) => Firing;

    public override void AI()
    {
        Projectile.velocity = Vector2.Zero;
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            var sys = ModContent.GetInstance<ApothecarySystem>();
            if (!sys.AwakeningActive || (int)Projectile.ai[2] != sys.AwakeningSerial)
            {
                Projectile.Kill();
                return;
            }
        }

        if (!Main.dedServ && Elapsed == TelegraphTicks)
        {
            BattleEffects.Play("Rift", Projectile.Center, 0.62f, 0.3f, 2);
            BattleEffects.Kick(Projectile.Center, 2.8f, 900f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Vector2 bottom = new(Projectile.Center.X, Projectile.Bottom.Y);
        Vector2 top = new(Projectile.Center.X, Projectile.Top.Y);
        float flash = BattleEffects.Flash;

        if (!Firing)
        {
            float prog = Elapsed / (float)TelegraphTicks;
            float halfW = MathHelper.Lerp(26f, 10f, prog);
            Color warn = Color.Lerp(ApothecaryCatalog.PsyTint, ApothecaryCatalog.GoldHot, prog) * (0.45f + 0.45f * prog);
            EngineEffects.GroundBrackets(bottom, halfW + 4f, 24f, warn, 2f);
            BattleEffects.Line(bottom - new Vector2(halfW, 0f), top - new Vector2(halfW, 0f), warn * 0.55f, 2f);
            BattleEffects.Line(bottom + new Vector2(halfW, 0f), top + new Vector2(halfW, 0f), warn * 0.55f, 2f);
            return false;
        }

        float fireProg = (Elapsed - TelegraphTicks) / (float)(TotalTicks - TelegraphTicks);
        float alpha = (1f - fireProg) * MathHelper.Lerp(0.75f, 1f, flash);
        float w = MathHelper.Lerp(26f, 8f, fireProg);
        BattleEffects.Line(bottom, top, ApothecaryCatalog.InkDark * (alpha * 0.9f), w + 6f);
        BattleEffects.Line(bottom, top, new Color(184, 92, 255) * alpha, w);
        BattleEffects.Line(bottom, top, Color.White * alpha, Math.Max(2f, w * 0.35f));
        return false;
    }
}

/// <summary>
/// World-space renderer anchor for the Psychic Awakening Ritual.
/// Draws the 2x2 pixel-snapped Astral Conduit Obelisk, orbiting Pylons, Harmonic Resonance Nodes,
/// and Perils tether beams inside Terraria's native projectile draw pass (zero SpriteBatch Begin/End).
/// </summary>
public sealed class ApothecaryRitualAnchor : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;
    }

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 600;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;
        Projectile.hide = true;
    }

    public override void DrawBehind(int index, List<int> behindNPCsAndTiles, List<int> behindNPCs, List<int> behindProjectiles, List<int> overPlayers, List<int> overWiresUI)
    {
        behindNPCs.Add(index);
    }

    public override void AI()
    {
        var sys = ModContent.GetInstance<ApothecarySystem>();
        if (!sys.AwakeningActive || (int)Projectile.ai[0] != sys.AwakeningSerial)
        {
            Projectile.Kill();
            return;
        }
        Projectile.Center = sys.AwakeningAnchor;
        Projectile.timeLeft = 60;
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center - Vector2.UnitY * 44f, 0.55f, 0.38f, 0.92f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        var sys = ModContent.GetInstance<ApothecarySystem>();
        if (!sys.AwakeningActive)
            return false;

        float time = (Main.GameUpdateCount % 100000) * 0.05f;
        float flash = BattleEffects.Flash;
        Vector2 basePos = sys.AwakeningAnchor;
        Vector2 core = basePos - Vector2.UnitY * 56f;

        // 1. Subtle astral ground mandala (strictly non-destructive visual overlay)
        Color mandalaColor = Color.Lerp(ApothecaryCatalog.PsyTint, ApothecaryCatalog.GoldHot, sys.AwakeningProgress / 100f);
        EngineEffects.GroundEllipse(basePos - Vector2.UnitY * 2f, 92f, 18f, ApothecaryCatalog.InkDark * 0.85f, 4f, 24);
        EngineEffects.GroundEllipse(basePos - Vector2.UnitY * 2f, 88f, 16f, mandalaColor * (0.65f * flash), 2f, 24);

        // 2. Central 2x2 pixel-snapped Astral Conduit Obelisk (3-value cluster: ink, dark slate, steel, violet-gold core)
        Color slateDark = new(34, 32, 48);
        Color slateMid = new(62, 60, 86);
        ApothecaryDrawUtil.OutlinedBox(basePos - Vector2.UnitY * 8f, 38, 12, slateDark, ApothecaryCatalog.InkDark);
        ApothecaryDrawUtil.OutlinedBox(basePos - Vector2.UnitY * 28f, 22, 32, slateMid, ApothecaryCatalog.InkDark);
        ApothecaryDrawUtil.OutlinedBox(basePos - Vector2.UnitY * 56f, 14, 28, slateDark, ApothecaryCatalog.InkDark);
        float bob = MathF.Sin(time * 1.6f) * 4f;
        Vector2 crystal = core - Vector2.UnitY * (16f + bob);
        ApothecaryDrawUtil.OutlinedBox(crystal, 12, 18, mandalaColor, ApothecaryCatalog.InkDark);
        ApothecaryDrawUtil.PixelRect(crystal, 4, 10, Color.White * flash);

        // Orbiting 3 rune pylons
        for (int i = 0; i < 3; i++)
        {
            float ang = time * 0.9f + i * MathHelper.TwoPi / 3f;
            Vector2 p = core + new Vector2(MathF.Cos(ang) * 46f, MathF.Sin(ang) * 14f - 8f);
            ApothecaryDrawUtil.OutlinedBox(p, 8, 12, ApothecaryCatalog.PsyTint, ApothecaryCatalog.InkDark);
            ApothecaryDrawUtil.PixelRect(p, 4, 4, ApothecaryCatalog.GoldHot * flash);
        }

        // 3. Perils warning ring when a Perils Conduit is charging
        if (sys.PerilsTelegraphRatio > 0.01f)
        {
            float r = MathHelper.Lerp(170f, 42f, sys.PerilsTelegraphRatio);
            Color warn = Color.Lerp(new Color(220, 64, 150), new Color(255, 76, 66), sys.PerilsTelegraphRatio);
            BattleEffects.Ring(core, r + 2f, ApothecaryCatalog.InkDark * 0.85f, 4f, 24);
            BattleEffects.Ring(core, r, warn * (0.85f * flash), 2f, 24);
        }

        // 4. Interactive Harmonic Resonance Nodes (stand in ring OR press [C] to attune!)
        for (int i = 0; i < ApothecarySystem.MaxNodes; i++)
        {
            if (!sys.GetNodeView(i, out Vector2 nodePos, out float fillRatio))
                continue;

            float pulse = 0.85f + 0.15f * MathF.Sin(time * 2.4f + i * 2f);
            // Vertical light beacon so player can spot it immediately even at low effects
            BattleEffects.Line(nodePos, nodePos - Vector2.UnitY * 140f, ApothecaryCatalog.ImplantTint * (0.28f * flash), 6f);
            BattleEffects.Line(nodePos, nodePos - Vector2.UnitY * 140f, ApothecaryCatalog.GoldHot * (0.65f * flash), 2f);

            // Outer stand-in capture ring (radius 64px)
            BattleEffects.Ring(nodePos, 66f, ApothecaryCatalog.InkDark * 0.85f, 4f, 20);
            BattleEffects.Ring(nodePos, 64f, ApothecaryCatalog.ImplantTint * (0.85f * pulse), 2f, 20);

            // Filling progress arc as player attunes!
            if (fillRatio > 0.01f)
            {
                BattleEffects.Ring(nodePos, 54f, ApothecaryCatalog.GoldHot * flash, 4f, 20, -MathHelper.PiOver2, MathHelper.TwoPi * fillRatio);
            }

            // Center sigil diamond
            Vector2 sigil = nodePos - Vector2.UnitY * (18f + MathF.Sin(time * 2f + i) * 3f);
            ApothecaryDrawUtil.OutlinedBox(sigil, 14, 14, ApothecaryCatalog.ImplantTint, ApothecaryCatalog.InkDark, MathHelper.PiOver4);
            ApothecaryDrawUtil.PixelRect(sigil, 6, 6, ApothecaryCatalog.GoldHot, MathHelper.PiOver4);

            // Faint harmonic tether to main obelisk
            BattleEffects.Line(sigil, crystal, ApothecaryCatalog.ImplantTint * (0.35f * flash), 2f);
        }

        return false;
    }
}
