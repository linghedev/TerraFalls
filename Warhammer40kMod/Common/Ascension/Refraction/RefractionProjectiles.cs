using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

internal interface IRefractionOwnedProj
{
    ushort EncounterSerial { get; }
}

/// <summary>
/// Hostile crystal lance that travels to a visible Fold Vertex, glints for 10 ticks,
/// then folds cleanly onto a sharp angled exit trajectory.
/// ai[0]: EncounterSerial
/// ai[1]: Fold delay ticks (time until vertex)
/// ai[2]: Turn angle in radians (used if PostFoldVel wasn't explicitly set)
/// </summary>
public sealed class RefractionFoldedLanceProj : ModProjectile, IRefractionOwnedProj
{
    private const int GlintTicks = 11;

    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";
    public ushort EncounterSerial => (ushort)Projectile.ai[0];

    private Vector2 _foldVertex;
    private Vector2 _postFoldVel;
    private bool _initialized;
    private bool _folded;

    internal void SetFoldPlan(Vector2 vertex, Vector2 postVel)
    {
        _foldVertex = vertex;
        _postFoldVel = postVel;
        _initialized = true;
    }

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1000;
    }

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 170;
        CooldownSlot = ImmunityCooldownID.Bosses;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(_initialized);
        if (!_initialized) return;
        writer.Write(_foldVertex.X);
        writer.Write(_foldVertex.Y);
        writer.Write(_postFoldVel.X);
        writer.Write(_postFoldVel.Y);
        writer.Write(_folded);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        _initialized = reader.ReadBoolean();
        if (!_initialized) return;
        _foldVertex = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        _postFoldVel = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        _folded = reader.ReadBoolean();
    }

    private void EnsurePlan()
    {
        if (_initialized) return;
        float foldTicks = MathF.Max(14f, Projectile.ai[1]);
        _foldVertex = Projectile.Center + Projectile.velocity * foldTicks;
        float speed = MathF.Max(10f, Projectile.velocity.Length() * 1.38f);
        _postFoldVel = Projectile.velocity.SafeNormalize(Vector2.UnitX).RotatedBy(Projectile.ai[2]) * speed;
        _initialized = true;
    }

    public override bool? CanDamage()
    {
        int foldTick = Math.Max(12, (int)Projectile.ai[1]);
        int age = (int)Projectile.localAI[0];
        // Brief pause at the fold vertex is a readable tell, not an ambush contact hitbox
        if (age >= foldTick && age < foldTick + GlintTicks) return false;
        return null;
    }

    public override void AI()
    {
        EnsurePlan();
        Projectile.localAI[0]++;
        int age = (int)Projectile.localAI[0];
        int foldTick = Math.Max(12, (int)Projectile.ai[1]);

        if (age < foldTick)
        {
            Projectile.rotation = Projectile.velocity.ToRotation();
        }
        else if (age < foldTick + GlintTicks)
        {
            if (age == foldTick)
            {
                _foldVertex = Projectile.Center;
                BattleEffects.Play("Blink", Projectile.Center, 0.34f, 0.32f, 3);
            }
            Projectile.velocity = Vector2.Zero;
            Projectile.rotation = _postFoldVel.ToRotation();
        }
        else if (!_folded)
        {
            _folded = true;
            Projectile.velocity = _postFoldVel;
            Projectile.rotation = Projectile.velocity.ToRotation();
            if (!Main.dedServ)
            {
                BattleEffects.Play("Split", Projectile.Center, 0.38f, 0.24f, 3);
                BattleEffects.Burst(Projectile.Center, RefractionPalette.GoldBright, 6, 3.8f);
            }
        }
        else
        {
            Projectile.rotation = Projectile.velocity.ToRotation();
        }

        if (!Main.dedServ)
        {
            float flash = BattleEffects.Flash;
            Color light = _folded ? RefractionPalette.GoldBright : RefractionPalette.CrystalBright;
            Lighting.AddLight(Projectile.Center, light.ToVector3() * (0.38f * flash));
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        EnsurePlan();

        SpriteBatch sb = Main.spriteBatch;
        int age = (int)Projectile.localAI[0];
        int foldTick = Math.Max(12, (int)Projectile.ai[1]);
        float alpha = MathHelper.Clamp(Projectile.timeLeft / 18f, 0f, 1f);

        // Before folding: crisp dashed trajectory preview from vertex along post-fold exit vector!
        if (!_folded)
        {
            bool glinting = age >= foldTick;
            Vector2 exitDir = _postFoldVel.SafeNormalize(Vector2.UnitX);
            Vector2 previewEnd = _foldVertex + exitDir * (glinting ? 380f : 260f);
            Color guideCol = (glinting ? RefractionPalette.GoldBright : RefractionPalette.CrystalBright)
                * ((glinting ? 0.85f : 0.48f) * alpha);

            if (!glinting)
                RefractionDraw.WorldDashedLine(sb, Projectile.Center, _foldVertex, RefractionPalette.CrystalBright * (0.35f * alpha), 2f, 10f, 8f, age * 1.5f);

            RefractionDraw.WorldDashedLine(sb, _foldVertex, previewEnd, guideCol, glinting ? 4f : 2f, 14f, 8f, -age * 2f);

            // Fold vertex crystal prism marker
            float dia = glinting ? 12f : 8f;
            RefractionDraw.WorldDiamond(sb, _foldVertex, dia, dia,
                RefractionPalette.Ink * alpha,
                (glinting ? RefractionPalette.GoldMid : RefractionPalette.CrystalMid) * alpha,
                (glinting ? RefractionPalette.GoldHot : RefractionPalette.CrystalCore) * alpha,
                age * 0.08f);
        }

        // Projectile spear silhouette (2x2 pixel stepped)
        Vector2 heading = Projectile.rotation.ToRotationVector2();
        Vector2 tail = Projectile.Center - heading * (_folded ? 34f : 22f);
        Vector2 tip = Projectile.Center + heading * 14f;
        Color outer = _folded ? RefractionPalette.GoldMid : RefractionPalette.CrystalMid;
        Color core = _folded ? RefractionPalette.GoldHot : RefractionPalette.CrystalCore;

        RefractionDraw.WorldBeam(sb, tail, tip, outer, _folded ? RefractionPalette.GoldBright : RefractionPalette.CrystalBright,
            core, _folded ? 8f : 6f, alpha);
        RefractionDraw.WorldDiamond(sb, Projectile.Center, 7f, 5f,
            RefractionPalette.Ink * alpha, outer * alpha, core * alpha, Projectile.rotation);
        return false;
    }
}

/// <summary>
/// Giant crystal lance raining from the moving Fractured Cosmic Astrolabe in Phase III &amp; IV.
/// ai[0]: EncounterSerial
/// ai[1]: 0 = angled salvo lance, 1 = heavy unreflected astrolabe beam column
/// ai[2]: Telegraph hold ticks before launch
/// </summary>
public sealed class RefractionSkyLanceProj : ModProjectile, IRefractionOwnedProj
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";
    public ushort EncounterSerial => (ushort)Projectile.ai[0];
    private bool IsHeavyColumn => Projectile.ai[1] >= 0.5f;
    private int TelegraphTicks => Math.Max(0, (int)Projectile.ai[2]);
    private int Age => (int)Projectile.localAI[0];
    private bool Launched => Age >= TelegraphTicks;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 180;
        CooldownSlot = ImmunityCooldownID.Bosses;
    }

    public override bool ShouldUpdatePosition() => Launched;
    public override bool? CanDamage() => Launched ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!Launched) return false;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitY);
        float len = IsHeavyColumn ? 190f : 112f;
        float width = IsHeavyColumn ? 34f : 18f;
        float dist = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Projectile.Center - dir * len, Projectile.Center + dir * 24f, width, ref dist);
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        Projectile.rotation = Projectile.velocity.ToRotation();

        if (Age == TelegraphTicks)
        {
            if (!Main.dedServ)
                BattleEffects.Play("Las", Projectile.Center, IsHeavyColumn ? 0.68f : 0.44f, IsHeavyColumn ? -0.25f : 0.12f, 4);
        }

        if (!Main.dedServ && Launched)
        {
            Lighting.AddLight(Projectile.Center,
                (IsHeavyColumn ? RefractionPalette.HazardBright : RefractionPalette.GoldBright).ToVector3()
                * (0.55f * BattleEffects.Flash));
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        SpriteBatch sb = Main.spriteBatch;
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitY);

        if (!Launched)
        {
            float frac = TelegraphTicks > 0 ? MathHelper.Clamp(Age / (float)TelegraphTicks, 0f, 1f) : 1f;
            bool imminent = frac >= 0.72f;
            Vector2 laneEnd = Projectile.Center + dir * 1050f;
            Color warnCol = imminent ? RefractionPalette.HazardBright : RefractionPalette.GoldBright;

            // Always readable even when ShowBattleSky is OFF or ReduceFlashes is ON
            RefractionDraw.WorldLine(sb, Projectile.Center, laneEnd,
                warnCol * (imminent ? 0.24f : 0.10f), IsHeavyColumn ? 32f : 16f);
            RefractionDraw.WorldDashedLine(sb, Projectile.Center, laneEnd,
                warnCol * (0.52f + 0.42f * frac), imminent ? 4f : 2f, 18f, 10f, -Age * 3f);

            // Converging star reticle near anchor elevation
            var sys = RefractionSystem.Current;
            if (sys.State.Active && MathF.Abs(dir.Y) > 0.1f)
            {
                float tFloor = (sys.State.Anchor.Y - Projectile.Center.Y) / dir.Y;
                if (tFloor > 0f && tFloor < 1200f)
                {
                    Vector2 groundPt = Projectile.Center + dir * tFloor;
                    float r = MathHelper.Lerp(36f, 10f, frac);
                    RefractionDraw.WorldBracket(sb, groundPt, r, warnCol * (0.75f + 0.25f * frac), frac * 1.4f, imminent ? 4f : 2f);
                }
            }
            return false;
        }

        float fade = MathHelper.Clamp(Projectile.timeLeft / 18f, 0f, 1f);
        float beamLen = IsHeavyColumn ? 210f : 124f;
        float thick = IsHeavyColumn ? 22f : 12f;
        Vector2 tail = Projectile.Center - dir * beamLen;
        Vector2 tip = Projectile.Center + dir * 24f;

        Color outer = IsHeavyColumn ? RefractionPalette.HazardDark : RefractionPalette.GoldDark;
        Color mid = IsHeavyColumn ? RefractionPalette.HazardMid : RefractionPalette.GoldMid;
        Color core = IsHeavyColumn ? RefractionPalette.GoldHot : RefractionPalette.CrystalCore;

        RefractionDraw.WorldBeam(sb, tail, tip, outer, mid, core, thick, fade);

        // Faceted crystal spearhead
        RefractionDraw.WorldDiamond(sb, Projectile.Center + dir * 10f, 14f, 8f,
            RefractionPalette.Ink * fade, mid * fade, core * fade, Projectile.rotation);
        return false;
    }
}

/// <summary>
/// High-speed crescent mirror slash emitted by RefractionAvatar dashes and mirror clones.
/// ai[0]: EncounterSerial
/// ai[1]: 0 = true avatar slash (gold-cyan), 1 = mirror-clone slash (sapphire)
/// </summary>
public sealed class RefractionMirrorSlashProj : ModProjectile, IRefractionOwnedProj
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";
    public ushort EncounterSerial => (ushort)Projectile.ai[0];
    private bool IsClone => Projectile.ai[1] >= 0.5f;

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 28;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 95;
        CooldownSlot = ImmunityCooldownID.Bosses;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        Projectile.rotation = Projectile.velocity.ToRotation();
        Projectile.velocity *= 1.012f;
        if (Projectile.velocity.LengthSquared() > 19f * 19f)
            Projectile.velocity = Vector2.Normalize(Projectile.velocity) * 19f;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center,
                (IsClone ? RefractionPalette.CrystalBright : RefractionPalette.GoldBright).ToVector3()
                * (0.4f * BattleEffects.Flash));
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        SpriteBatch sb = Main.spriteBatch;
        float fade = MathHelper.Clamp(Projectile.timeLeft / 18f, 0f, 1f);
        float rot = Projectile.rotation;
        Color outer = IsClone ? RefractionPalette.CrystalDark : RefractionPalette.GoldDark;
        Color mid = IsClone ? RefractionPalette.CrystalBright : RefractionPalette.GoldBright;
        Color core = RefractionPalette.CrystalCore;

        // 3-tier pixel crescent arc
        const int segs = 8;
        float radius = IsClone ? 24f : 30f;
        Vector2 origin = Projectile.Center - rot.ToRotationVector2() * (radius * 0.45f);
        for (int i = 0; i < segs; i++)
        {
            float t0 = (i / (float)segs) * 2f - 1f;
            float t1 = ((i + 1) / (float)segs) * 2f - 1f;
            float a0 = rot + t0 * 0.95f;
            float a1 = rot + t1 * 0.95f;
            float bell = 1f - MathF.Abs((t0 + t1) * 0.5f) * 0.65f;
            Vector2 p0 = origin + a0.ToRotationVector2() * radius;
            Vector2 p1 = origin + a1.ToRotationVector2() * radius;

            RefractionDraw.WorldLine(sb, p0, p1, RefractionPalette.Ink * (0.9f * fade), 8f * bell + 2f);
            RefractionDraw.WorldLine(sb, p0, p1, outer * fade, 6f * bell);
            RefractionDraw.WorldLine(sb, p0, p1, mid * fade, 4f * bell);
            RefractionDraw.WorldLine(sb, p0, p1, core * (fade * BattleEffects.Flash), 2f);
        }
        return false;
    }
}

/// <summary>
/// Phase II Positive Space lattice sweep beam.
/// Explicitly deals ZERO damage to any player sheltered inside an active Negative Space cutout!
/// </summary>
public sealed class RefractionNegSweepProj : ModProjectile, IRefractionOwnedProj
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/WarpFlameProjectile";
    public ushort EncounterSerial => (ushort)Projectile.ai[0];

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 800;
    }

    public override void SetDefaults()
    {
        Projectile.width = 40;
        Projectile.height = 40;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 78;
        CooldownSlot = ImmunityCooldownID.Bosses;
    }

    public override bool CanHitPlayer(Player target)
    {
        var s = RefractionSystem.Current.State;
        if (!s.Active || s.Serial != EncounterSerial) return false;
        if (s.Stage != RefractionStage.Phase2 || s.PuzzleInverted) return false;
        // Negative Space refuge is 100% authoritative!
        if (s.IsInsideNegativeSpace(target.Center)) return false;
        return true;
    }

    public override void AI()
    {
        var s = RefractionSystem.Current.State;
        if (s.Stage != RefractionStage.Phase2 || s.PuzzleInverted)
        {
            Projectile.Kill();
            return;
        }
        Projectile.rotation = MathHelper.PiOver2;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        var s = RefractionSystem.Current.State;
        SpriteBatch sb = Main.spriteBatch;
        bool inNeg = s.IsInsideNegativeSpace(Projectile.Center);
        float fade = MathHelper.Clamp(Projectile.timeLeft / 14f, 0f, 1f) * (inNeg ? 0.16f : 0.92f);

        Vector2 top = Projectile.Center - Vector2.UnitY * 52f;
        Vector2 bot = Projectile.Center + Vector2.UnitY * 52f;
        RefractionDraw.WorldBeam(sb, top, bot,
            RefractionPalette.HazardDark, RefractionPalette.HazardMid, RefractionPalette.HazardBright,
            inNeg ? 4f : 14f, fade);

        if (!inNeg)
        {
            RefractionDraw.WorldDiamond(sb, Projectile.Center, 12f, 16f,
                RefractionPalette.Ink * fade, RefractionPalette.HazardMid * fade, RefractionPalette.GoldHot * fade);
        }
        return false;
    }
}

/// <summary>
/// Friendly folded echo bolt emitted by the victory relic RefractionLens (Astrolabe's Diadem).
/// Glides to a flank mirror-glint, then folds cleanly into the marked enemy!
/// ai[0]: target NPC index (-1 if free aim)
/// ai[1]: fold tick (default 9)
/// </summary>
public sealed class RefractionEchoBoltProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";
    private bool _folded;

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Generic;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = 2;
        Projectile.timeLeft = 66;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        int age = (int)Projectile.localAI[0];
        int foldAt = Math.Max(6, (int)Projectile.ai[1]);

        if (age == foldAt && !_folded)
        {
            _folded = true;
            NPC target = ResolveTarget();
            Vector2 dir = target != null
                ? (target.Center - Projectile.Center).SafeNormalize(Projectile.velocity.SafeNormalize(Vector2.UnitX))
                : Projectile.velocity.SafeNormalize(Vector2.UnitX);
            Projectile.velocity = dir * 18f;
            if (!Main.dedServ)
            {
                BattleEffects.Play("Blink", Projectile.Center, 0.25f, 0.42f, 2);
                BattleEffects.Burst(Projectile.Center, RefractionPalette.CrystalBright, 4, 2.6f);
            }
        }
        else if (_folded)
        {
            NPC target = ResolveTarget();
            if (target != null)
            {
                Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 18f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.14f);
            }
        }
        else
        {
            Projectile.velocity *= 0.94f;
        }

        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, RefractionPalette.CrystalBright.ToVector3() * (0.35f * BattleEffects.Flash));
    }

    private NPC ResolveTarget()
    {
        int idx = (int)Projectile.ai[0];
        if ((uint)idx < Main.maxNPCs)
        {
            NPC n = Main.npc[idx];
            if (n.active && n.CanBeChasedBy() && !n.friendly) return n;
        }
        NPC best = null;
        float bestD = 540f * 540f;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (!n.CanBeChasedBy() || n.friendly || n.immortal) continue;
            float d = Projectile.Center.DistanceSQ(n.Center);
            if (d < bestD) { bestD = d; best = n; }
        }
        return best;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Main.dedServ)
            BattleEffects.Burst(target.Center, RefractionPalette.GoldBright, 5, 3.2f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        SpriteBatch sb = Main.spriteBatch;
        float fade = MathHelper.Clamp(Projectile.timeLeft / 12f, 0f, 1f);
        Vector2 dir = Projectile.rotation.ToRotationVector2();
        Color mid = _folded ? RefractionPalette.GoldBright : RefractionPalette.CrystalBright;
        Color outer = _folded ? RefractionPalette.GoldMid : RefractionPalette.CrystalMid;

        RefractionDraw.WorldBeam(sb, Projectile.Center - dir * 24f, Projectile.Center + dir * 10f,
            outer, mid, RefractionPalette.CrystalCore, _folded ? 6f : 4f, fade);
        RefractionDraw.WorldDiamond(sb, Projectile.Center, 5f, 4f,
            RefractionPalette.Ink * fade, mid * fade, RefractionPalette.CrystalCore * fade, Projectile.rotation);
        return false;
    }
}
