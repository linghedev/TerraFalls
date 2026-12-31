using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Content.Projectiles;

namespace Warhammer40kMod.Common.Ascension;

// ---------------------------------------------------------------------------
// 1. LASGUN RMB — Hot-Shot Overcharge Beam + Ionized Burn-Scar
// ---------------------------------------------------------------------------
public sealed class VeteransLasHotshotProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/Lasgun";

    private Vector2 Aim => Projectile.velocity.SafeNormalize(Vector2.UnitX);
    private Vector2 End => Projectile.Center + Aim * Projectile.localAI[1];
    private int Age => (int)Projectile.localAI[0];

    private int _validHits;
    private bool _refunded;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1280;
    }

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 24;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
        Projectile.ArmorPenetration = 14;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => Age <= 18 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Projectile.localAI[1] <= 4f) return false;
        float width = Age <= 3 ? 12f : 7f;
        return Targeting.Hits(targetHitbox, Projectile.Center, End, width);
    }

    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0f)
        {
            Vector2 hitEnd = Targeting.End(Projectile.Center, Aim, 1020f);
            Projectile.localAI[1] = Projectile.Distance(hitEnd);

            if (!Main.dedServ)
            {
                BattleEffects.Play("Las", Projectile.Center, 0.72f, -0.22f, 3);
                BattleEffects.Play("Overload", Projectile.Center, 0.36f, 0.28f, 2);
                BattleEffects.Kick(Projectile.Center, 3.0f);
                ArsenalFx.DirectionalSparks(Projectile.Center, Aim, DustID.RedTorch, 8, 5.4f, 0.32f, 1.15f);
                ArsenalFx.DirectionalSparks(hitEnd, -Aim, DustID.Torch, 9, 4.6f, 0.9f, 1.1f);
            }
        }

        Projectile.rotation = Aim.ToRotation();
        if (Main.dedServ) return;

        float flash = BattleEffects.Flash;
        if (Age < 5)
        {
            for (float d = 0f; d < Projectile.localAI[1]; d += 56f)
                Lighting.AddLight(Projectile.Center + Aim * d, 0.96f * flash, 0.24f * flash, 0.26f * flash);
        }
        else if (Age % (BattleEffects.Reduced ? 6 : 3) == 0 && Projectile.localAI[1] > 40f)
        {
            float sample = Main.rand.NextFloat(24f, Projectile.localAI[1] - 16f);
            ArsenalFx.DirectionalSparks(Projectile.Center + Aim * sample, -Vector2.UnitY, DustID.RedTorch, 1, 1.6f, 0.5f, 0.85f);
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        // Initial flash deals full Hot-Shot damage; lingering ionized scar deals 38% scorch ticks
        if (Age > 3)
            modifiers.SourceDamage *= 0.38f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.OnFire, 240);
        if (!Main.dedServ)
            ArsenalFx.DirectionalSparks(target.Center, Aim, DustID.RedTorch, 5, 4.0f, 0.6f, 1.0f);

        if (Projectile.owner == Main.myPlayer && !_refunded)
        {
            Player owner = Main.player[Projectile.owner];
            if (VeteransUtil.IsValidRewardTarget(owner, target))
            {
                _validHits++;
                if (target.life <= 0 || _validHits >= 3)
                {
                    _refunded = true;
                    var vp = owner.GetModPlayer<VeteransPlayer>();
                    vp.LasCooldown = Math.Max(20, vp.LasCooldown - 45);
                }
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || Projectile.localAI[1] <= 4f) return false;

        Vector2 start = Projectile.Center;
        Vector2 end = End;
        float flash = BattleEffects.Flash;
        bool initial = Age <= 4;
        float fade = initial ? 1f : Math.Clamp(Projectile.timeLeft / 18f, 0f, 1f);

        Color outline = new(74, 14, 24);
        Color crimson = new(251, 57, 75);
        Color core = new(255, 242, 204);

        // 3-value pixel-snapped Hot-Shot beam
        float mainWidth = initial ? 12f : 6f * fade;
        ArsenalFx.PixelLine(start, end, outline * (0.90f * fade), mainWidth + 4f);
        ArsenalFx.PixelLine(start, end, crimson * (0.95f * fade), mainWidth);
        ArsenalFx.PixelLine(start, end, core * (fade * flash), MathF.Max(2f, mainWidth * 0.42f));

        // Muzzle diamond lens flare & stepped thermal reticle ticks
        if (initial)
        {
            ArsenalFx.ShockRing(start, 10f + Age * 2.5f, outline, core, 2f, 8, 0.90f);
            Vector2 perp = new(-Aim.Y, Aim.X);
            for (float d = 48f; d < Projectile.localAI[1] - 24f; d += 96f)
            {
                Vector2 pt = start + Aim * d;
                ArsenalFx.PixelLine(pt - perp * 8f, pt + perp * 8f, crimson * (0.85f * flash), 2f);
            }
        }
        else
        {
            // Stepped ionized scorch nodes along lingering scar
            for (float d = 32f; d < Projectile.localAI[1] - 16f; d += 64f)
            {
                Vector2 pt = start + Aim * d;
                ArsenalFx.PixelRect(pt, 4f, 4f, 0f, core * (fade * 0.85f * flash));
            }
        }

        return false;
    }
}

// ---------------------------------------------------------------------------
// 2. GAUSS FLAYER RMB — Molecular Flay Tether (Chaining Arc + Ichor Rupture)
// ---------------------------------------------------------------------------
public sealed class VeteransGaussArcProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/GaussFlayer";

    private const int MaxChains = 3;
    private const float BeamRange = 760f;
    private const float ChainRange = 240f;

    private Vector2 Aim => Projectile.velocity.SafeNormalize(Vector2.UnitX);
    private int Age => (int)Projectile.localAI[0];

    // Stored chain path for crisp deterministic rendering across the 14-tick flash
    private readonly List<Vector2> _nodes = new(5);
    private readonly List<int> _hitTargets = new(4);
    private bool _missed;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 16;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 55;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => Age <= 2 ? null : false;

    private void ResolveChain()
    {
        _nodes.Clear();
        _hitTargets.Clear();
        _nodes.Add(Projectile.Center);

        Vector2 wallEnd = Targeting.End(Projectile.Center, Aim, BeamRange);
        float maxDist = Projectile.Distance(wallEnd);

        // Find closest valid enemy along the initial ray
        int first = -1;
        float firstDist = maxDist + 16f;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!VeteransUtil.CanTargetNpc(npc)) continue;
            if (!Targeting.Hits(npc.Hitbox, Projectile.Center, wallEnd, 14f)) continue;
            float d = Projectile.Distance(npc.Center);
            if (d < firstDist)
            {
                firstDist = d;
                first = npc.whoAmI;
            }
        }

        if (first < 0)
        {
            _missed = true;
            _nodes.Add(wallEnd);
            if (!Main.dedServ)
            {
                BattleEffects.Play("Gauss", Projectile.Center, 0.56f, -0.30f, 3);
                ArsenalFx.DirectionalSparks(wallEnd, -Aim, DustID.GreenTorch, 6, 3.2f, 0.9f, 0.9f);
            }
            return;
        }

        _missed = false;
        _hitTargets.Add(first);
        Vector2 curr = Main.npc[first].Center;
        _nodes.Add(curr);

        // Chain to up to MaxChains additional targets within ChainRange + LoS
        for (int c = 0; c < MaxChains; c++)
        {
            int next = -1;
            float bestDistSq = ChainRange * ChainRange;
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (!VeteransUtil.CanTargetNpc(npc)) continue;
                if (_hitTargets.Contains(npc.whoAmI)) continue;
                float dSq = Vector2.DistanceSquared(curr, npc.Center);
                if (dSq >= bestDistSq) continue;
                if (!Collision.CanHitLine(curr, 2, 2, npc.position, npc.width, npc.height)) continue;
                bestDistSq = dSq;
                next = npc.whoAmI;
            }

            if (next < 0) break;
            _hitTargets.Add(next);
            curr = Main.npc[next].Center;
            _nodes.Add(curr);
        }

        if (!Main.dedServ)
        {
            BattleEffects.Play("Gauss", Projectile.Center, 0.72f, -0.24f, 3);
            if (_hitTargets.Count > 1)
                BattleEffects.Play("Split", _nodes[1], 0.44f, 0.16f, 2);
            BattleEffects.Kick(Projectile.Center, 3.0f);
            for (int i = 1; i < _nodes.Count; i++)
                ArsenalFx.DirectionalSparks(_nodes[i], _nodes[i] - _nodes[i - 1], DustID.GreenTorch, 7, 4.6f, 0.9f, 1.1f);
        }
    }

    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0f)
            ResolveChain();

        Projectile.rotation = Aim.ToRotation();
        if (Main.dedServ) return;

        float flash = BattleEffects.Flash;
        for (int i = 1; i < _nodes.Count; i++)
            Lighting.AddLight(_nodes[i], 0.36f * flash, 0.92f * flash, 0.24f * flash);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_missed || _hitTargets.Count == 0)
            return false;

        for (int i = 0; i < _hitTargets.Count; i++)
        {
            int idx = _hitTargets[i];
            if ((uint)idx < Main.maxNPCs && Main.npc[idx].active && Main.npc[idx].Hitbox.Intersects(targetHitbox))
                return true;
        }
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        int order = _hitTargets.IndexOf(target.whoAmI);
        float chainFalloff = order switch
        {
            0 => 1.00f,
            1 => 0.88f,
            2 => 0.78f,
            _ => 0.70f
        };
        modifiers.SourceDamage *= chainFalloff;

        // Deliberate LMB->RMB synergy: enemies already afflicted with Ichor suffer Atom-Strip Rupture
        if (target.HasBuff(BuffID.Ichor))
        {
            modifiers.SourceDamage *= 1.35f;
            modifiers.ArmorPenetration += 25;
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        bool wasIchor = target.HasBuff(BuffID.Ichor);
        target.AddBuff(BuffID.Ichor, 240);
        target.AddBuff(ModContent.BuffType<VeteransGaussRiftDebuff>(), 240);

        if (!Main.dedServ)
        {
            BattleEffects.Burst(target.Center, wasIchor ? new Color(228, 255, 194) : new Color(82, 232, 62), wasIchor ? 12 : 7, wasIchor ? 5.6f : 3.8f);
            if (wasIchor)
                BattleEffects.Kick(target.Center, 2.2f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _nodes.Count < 2) return false;

        float fade = Math.Clamp(Projectile.timeLeft / 12f, 0f, 1f);
        float flash = BattleEffects.Flash;
        Color outline = new(16, 38, 24);
        Color gauss = new(82, 232, 62);
        Color core = new(228, 255, 194);
        int seed = Projectile.whoAmI * 41 + (Age / 3) * 17;

        for (int i = 0; i < _nodes.Count - 1; i++)
        {
            Vector2 a = _nodes[i];
            Vector2 b = _nodes[i + 1];
            float width = i == 0 ? (_missed ? 4f : 6f) : 4f;
            float jitter = _missed ? 4f : (i == 0 ? 7f : 11f);

            ArsenalFx.PixelLine(a, b, outline * (0.78f * fade), width + 4f);
            ArsenalFx.JaggedBolt(a, b, gauss, core, width, jitter, seed + i * 29, i == 0 ? 8 : 6, fade);
        }

        // Crisp Necron triangular atom-strip glyphs on each chained enemy node
        if (!_missed)
        {
            for (int i = 1; i < _nodes.Count; i++)
            {
                Vector2 c = _nodes[i];
                float r = 14f + Age * 1.4f;
                ArsenalFx.ShockRing(c, r, outline, core, 2f, 3, fade * 0.92f);
                ArsenalFx.PixelRect(c, 6f, 6f, MathHelper.PiOver4, gauss * (fade * flash));
            }
        }

        return false;
    }
}

// ---------------------------------------------------------------------------
// 3. MELTAGUN RMB — Slag-Breach Thermal Lance + Persistent Molten Slag Vent
// ---------------------------------------------------------------------------
public sealed class VeteransMeltaLanceProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/Meltagun";

    private const float MaxRange = 340f;
    private Vector2 Aim => Projectile.velocity.SafeNormalize(Vector2.UnitX);
    private Vector2 End => Projectile.Center + Aim * Projectile.localAI[1];
    private int Age => (int)Projectile.localAI[0];
    private bool _slagSpawned;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 700;
    }

    public override void SetDefaults()
    {
        Projectile.width = 18;
        Projectile.height = 18;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 14;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ArmorPenetration = 45;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => Age <= 3 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Projectile.localAI[1] > 4f && Targeting.Hits(targetHitbox, Projectile.Center, End, 15f);

    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0f)
        {
            Vector2 wallEnd = Targeting.End(Projectile.Center, Aim, MaxRange);
            float dist = Projectile.Distance(wallEnd);
            Vector2 slagAnchor = wallEnd;

            // If an enemy stands in the thermal lance, anchor the slag core at the closest hit enemy
            float closestEnemyDist = dist;
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (!VeteransUtil.CanTargetNpc(npc)) continue;
                if (!Targeting.Hits(npc.Hitbox, Projectile.Center, wallEnd, 15f)) continue;
                float d = Projectile.Distance(npc.Center);
                if (d < closestEnemyDist)
                {
                    closestEnemyDist = d;
                    slagAnchor = npc.Center;
                }
            }

            Projectile.localAI[1] = dist;

            if (Projectile.owner == Main.myPlayer && !_slagSpawned)
            {
                _slagSpawned = true;
                SpawnSlagVent(slagAnchor);
            }

            if (!Main.dedServ)
            {
                BattleEffects.Play("Melta", Projectile.Center, 0.78f, -0.22f, 3);
                BattleEffects.Play("Burst", slagAnchor, 0.50f, -0.18f, 2);
                BattleEffects.Kick(Projectile.Center, 5.2f);
                ArsenalFx.DirectionalSparks(Projectile.Center, Aim, DustID.Torch, 10, 6.2f, 0.35f, 1.3f);
                ArsenalFx.DirectionalSparks(slagAnchor, -Aim, DustID.Torch, 12, 5.2f, 1.2f, 1.3f);
            }
        }

        Projectile.rotation = Aim.ToRotation();
        if (!Main.dedServ)
        {
            float flash = BattleEffects.Flash;
            Lighting.AddLight(End, 1.0f * flash, 0.48f * flash, 0.14f * flash);
        }
    }

    private void SpawnSlagVent(Vector2 anchor)
    {
        Player owner = Main.player[Projectile.owner];
        var vp = owner.GetModPlayer<VeteransPlayer>();

        // Cap 1 active slag vent per player: pop oldest cleanly
        Projectile old = vp.GetActiveMeltaSlag();
        if (old != null)
        {
            old.timeLeft = 1;
            old.netUpdate = true;
        }

        Vector2 ground = VeteransUtil.FindGroundPoint(anchor, 96);
        int slagDmg = Math.Max(1, (int)(Projectile.damage * 0.30f));
        int idx = Projectile.NewProjectile(
            Projectile.GetSource_FromThis(),
            ground - new Vector2(0f, 6f),
            Vector2.Zero,
            ModContent.ProjectileType<VeteransMeltaSlagProj>(),
            slagDmg,
            2.5f,
            Projectile.owner
        );
        if ((uint)idx < Main.maxProjectiles)
            vp.ActiveMeltaSlagProj = idx;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Projectile.Distance(target.Center) < 150f)
            modifiers.SourceDamage *= 1.30f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.OnFire3, 300);
        target.AddBuff(BuffID.Oiled, 300);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || Projectile.localAI[1] <= 4f) return false;

        float fade = Math.Clamp(Projectile.timeLeft / 10f, 0f, 1f);
        float flash = BattleEffects.Flash;
        Vector2 start = Projectile.Center;
        Vector2 end = End;
        Vector2 perp = new(-Aim.Y, Aim.X);

        Color outline = new(48, 22, 16);
        Color slag = new(255, 107, 30);
        Color core = new(255, 244, 184);

        // Triple-rail focused thermal lance
        ArsenalFx.PixelLine(start, end, outline * (0.92f * fade), 18f * fade);
        ArsenalFx.PixelLine(start, end, slag * (0.95f * fade), 12f * fade);
        ArsenalFx.PixelLine(start, end, core * (fade * flash), 4f * fade);

        // Flanking containment heat-rails
        for (int s = -1; s <= 1; s += 2)
        {
            Vector2 off = perp * (s * (8f * fade));
            ArsenalFx.PixelLine(start + Aim * 14f + off, end + off * 0.5f, slag * (0.72f * fade), 2f);
        }

        ArsenalFx.ShockRing(end, 14f + Age * 2.2f, outline, core, 4f * fade, 12, fade);
        return false;
    }
}

public sealed class VeteransMeltaSlagProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/Meltagun";

    private const float Radius = 66f;

    public override void SetDefaults()
    {
        Projectile.width = 132;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 150; // 2.5s
        Projectile.tileCollide = false;
        Projectile.ignoreWater = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 22;
        Projectile.ArmorPenetration = 35;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 closest = targetHitbox.ClosestPointInRect(Projectile.Center);
        return Vector2.DistanceSquared(Projectile.Center, closest) <= Radius * Radius
            && Collision.CanHitLine(Projectile.Center, 2, 2, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);
    }

    public override void AI()
    {
        if (Projectile.owner == Main.myPlayer)
        {
            Player owner = Main.player[Projectile.owner];
            if (owner.active && !owner.dead)
                owner.GetModPlayer<VeteransPlayer>().ActiveMeltaSlagProj = Projectile.whoAmI;
        }

        if (Main.dedServ) return;

        float flash = BattleEffects.Flash;
        Lighting.AddLight(Projectile.Center, 0.92f * flash, 0.38f * flash, 0.10f * flash);

        if (Main.GameUpdateCount % (BattleEffects.Reduced ? 9 : 4) == 0)
        {
            Vector2 pt = Projectile.Center + new Vector2(Main.rand.NextFloat(-Radius * 0.8f, Radius * 0.8f), Main.rand.NextFloat(-8f, 6f));
            ArsenalFx.DirectionalSparks(pt, -Vector2.UnitY, DustID.Torch, 1, 2.4f, 0.4f, 1.05f);
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        // Final pressure-pop tick hits harder
        if (Projectile.timeLeft <= 2)
            modifiers.SourceDamage *= 2.0f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.OnFire3, 210);
        target.AddBuff(BuffID.Oiled, 210);
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ)
        {
            BattleEffects.Play("Burst", Projectile.Center, 0.44f, 0.10f, 2);
            BattleEffects.Burst(Projectile.Center, new Color(255, 130, 44), 10, 4.8f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;

        float fade = Math.Clamp(Projectile.timeLeft / 20f, 0f, 1f);
        float pulse = 0.82f + 0.18f * MathF.Sin(Main.GameUpdateCount * 0.28f + Projectile.whoAmI);
        float flash = BattleEffects.Flash;
        Vector2 c = ArsenalFx.Snap2(Projectile.Center);

        Color outline = new(48, 22, 16);
        Color slag = new(255, 107, 30);
        Color core = new(255, 244, 184);

        // Ground molten slag slab (2px pixel-snapped, 3-tier value clusters)
        float halfW = Radius * 0.92f;
        ArsenalFx.PixelLine(c - Vector2.UnitX * (halfW + 4f), c + Vector2.UnitX * (halfW + 4f), outline * (0.90f * fade), 14f);
        ArsenalFx.PixelLine(c - Vector2.UnitX * halfW, c + Vector2.UnitX * halfW, slag * (0.92f * fade * pulse), 8f);
        ArsenalFx.PixelLine(c - Vector2.UnitX * (halfW * 0.65f), c + Vector2.UnitX * (halfW * 0.65f), core * (0.88f * fade * flash), 4f);

        // Crisp circular perimeter boundary markers (readable even at ReduceFlashes)
        ArsenalFx.ShockRing(c, Radius * 0.92f, outline * 0.7f, slag * 0.85f, 2f, 16, fade * 0.65f);
        return false;
    }
}

// ---------------------------------------------------------------------------
// 4. SONIC BLASTER RMB — Resonant Shatter Pulse (3-Beat Harmonic Implosion)
// ---------------------------------------------------------------------------
public sealed class VeteransSonicPulseProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/SonicBlaster";

    // ai[0]: 0 = traveling to plant point, 1 = pulsing 3-beat harmonic shatter
    // ai[1]: pulse tick counter (0..28)
    private bool Pulsing => Projectile.ai[0] >= 1f;
    private int PulseTick => (int)Projectile.ai[1];
    private int CurrentBeat => PulseTick < 8 ? 0 : PulseTick < 18 ? 1 : 2;
    private float CurrentRadius => CurrentBeat switch { 0 => 74f, 1 => 118f, _ => 162f };

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 60;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 9;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (!Pulsing)
        {
            Projectile.velocity = Vector2.Zero;
            Projectile.tileCollide = false;
            if (Projectile.owner == Main.myPlayer)
                BeginPulse(Projectile.Center - oldVelocity.SafeNormalize(Vector2.Zero) * 6f);
        }
        return false;
    }

    private void BeginPulse(Vector2 at)
    {
        Projectile.Center = at;
        Projectile.velocity = Vector2.Zero;
        Projectile.tileCollide = false;
        Projectile.ai[0] = 1f;
        Projectile.ai[1] = 0f;
        Projectile.timeLeft = 28;
        Projectile.netUpdate = true;

        if (!Main.dedServ)
        {
            BattleEffects.Play("Sonic", at, 0.74f, -0.24f, 3);
            BattleEffects.Kick(at, 2.6f);
        }
    }

    public override void AI()
    {
        if (!Pulsing)
        {
            Projectile.localAI[0]++;
            Projectile.rotation = Projectile.velocity.ToRotation();
            if (Projectile.owner == Main.myPlayer && Projectile.localAI[0] >= 22f)
                BeginPulse(Projectile.Center);

            if (!Main.dedServ && Projectile.localAI[0] % 3f == 0f)
                ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.PinkTorch, 1, 2.2f, 0.5f, 0.9f);
            return;
        }

        Projectile.ai[1]++;
        int t = PulseTick;

        // Beat transition audio & burst tells (ticks 1, 10, 20)
        if (!Main.dedServ && (t == 1 || t == 10 || t == 20))
        {
            float pitch = t == 1 ? -0.18f : t == 10 ? 0.04f : 0.24f;
            BattleEffects.Play(t == 20 ? "Wave" : "Sonic", Projectile.Center, t == 20 ? 0.66f : 0.54f, pitch, 3);
            BattleEffects.Kick(Projectile.Center, t == 20 ? 4.0f : 2.0f);
            BattleEffects.Burst(Projectile.Center, t == 20 ? new Color(255, 214, 240) : new Color(255, 92, 190), t == 20 ? 14 : 8, t == 20 ? 6.2f : 4.0f);
        }

        // Beat 1 gentle inward stagger pull on non-boss foes (server/SP authoritative)
        if (t == 4 && Main.netMode != NetmodeID.MultiplayerClient)
        {
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (!VeteransUtil.CanTargetNpc(npc, allowDummy: false) || npc.boss || npc.knockBackResist <= 0.05f)
                    continue;
                Vector2 toCenter = Projectile.Center - npc.Center;
                float dist = toCenter.Length();
                if (dist > 24f && dist <= 135f && Collision.CanHitLine(Projectile.Center, 2, 2, npc.position, npc.width, npc.height))
                {
                    npc.velocity = Vector2.Lerp(npc.velocity, (toCenter / dist) * 5.2f * npc.knockBackResist, 0.55f);
                    npc.netUpdate = true;
                }
            }
        }

        if (!Main.dedServ)
        {
            float flash = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.95f * flash, 0.34f * flash, 0.72f * flash);
        }
    }

    public override bool? CanDamage()
    {
        if (!Pulsing) return false;
        int t = PulseTick;
        // Distinct 3-beat damage windows
        return (t is >= 1 and <= 3) || (t is >= 10 and <= 12) || (t is >= 20 and <= 23) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!Pulsing) return false;
        float r = CurrentRadius;
        Vector2 closest = targetHitbox.ClosestPointInRect(Projectile.Center);
        return Vector2.DistanceSquared(Projectile.Center, closest) <= r * r
            && Collision.CanHitLine(Projectile.Center, 2, 2, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        int beat = CurrentBeat;
        float mult = beat switch { 0 => 0.55f, 1 => 0.75f, _ => 1.35f };
        bool resonated = target.HasBuff(BuffID.Confused) || target.HasBuff(ModContent.BuffType<VeteransDiscordDebuff>());
        if (beat == 2 && resonated)
            mult *= 1.40f;

        modifiers.SourceDamage *= mult;
        modifiers.Knockback *= beat == 2 ? 1.65f : 0.35f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Confused, 120);
        if (CurrentBeat >= 1)
            target.AddBuff(ModContent.BuffType<VeteransDiscordDebuff>(), 270);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;

        Vector2 c = ArsenalFx.Snap2(Projectile.Center);
        float flash = BattleEffects.Flash;
        Color outline = new(45, 14, 43);
        Color neon = new(255, 92, 190);
        Color core = new(255, 214, 240);

        if (!Pulsing)
        {
            ArsenalFx.ShockRing(c, 12f, outline, neon, 4f, 10, 0.92f);
            ArsenalFx.PixelRect(c, 6f, 6f, MathHelper.PiOver4 + Projectile.localAI[0] * 0.2f, core * flash);
            return false;
        }

        int beat = CurrentBeat;
        float r = CurrentRadius;
        float localPhase = beat == 0 ? PulseTick / 8f : beat == 1 ? (PulseTick - 8) / 10f : (PulseTick - 18) / 10f;
        float fade = Math.Clamp(1f - localPhase * 0.65f, 0.2f, 1f);
        float drawR = MathHelper.Lerp(r * 0.58f, r, Math.Clamp(localPhase, 0f, 1f));

        // Concentric shatter chord ring + 8 stepped equalizer ticks around perimeter
        ArsenalFx.ShockRing(c, drawR, outline, beat == 2 ? core : neon, beat == 2 ? 6f : 4f, 20, fade);
        ArsenalFx.ShockRing(c, drawR * 0.72f, outline * 0.7f, neon, 2f, 16, fade * 0.75f);

        for (int i = 0; i < 8; i++)
        {
            float a = i * MathHelper.PiOver4 + beat * 0.22f;
            Vector2 dir = a.ToRotationVector2();
            float barLen = (i % 2 == 0 ? 12f : 8f) * (1f + beat * 0.25f);
            ArsenalFx.PixelLine(c + dir * (drawR - barLen * 0.5f), c + dir * (drawR + barLen * 0.5f),
                (i % 2 == 0 ? core : neon) * (fade * flash), 4f);
        }

        return false;
    }
}

// ---------------------------------------------------------------------------
// 5. WARP STAFF RMB — Immaterium Singularity Rift + Homing Warp Shards
// ---------------------------------------------------------------------------
public sealed class VeteransWarpRiftProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Items/Weapons/WarpStaff";

    private const float PullRadius = 155f;
    private const float DamageRadius = 105f;

    // ai[1]: 0..3 charges fed by owner's LMB Warp / Ember FieldRay bolts
    private int Charges => Math.Clamp((int)Projectile.ai[1], 0, 3);

    public override void SetDefaults()
    {
        Projectile.width = 210;
        Projectile.height = 210;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 180; // 3.0s
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 22;
        Projectile.ArmorPenetration = 16;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => Projectile.localAI[0] % 24f <= 2f ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float r = DamageRadius + Charges * 12f;
        Vector2 closest = targetHitbox.ClosestPointInRect(Projectile.Center);
        return Vector2.DistanceSquared(Projectile.Center, closest) <= r * r
            && Collision.CanHitLine(Projectile.Center, 2, 2, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        int age = (int)Projectile.localAI[0];

        if (age == 1 && !Main.dedServ)
        {
            BattleEffects.Play("Rift", Projectile.Center, 0.54f, 0.18f, 2);
            BattleEffects.Play("Warp", Projectile.Center, 0.56f, -0.16f, 2);
            BattleEffects.Burst(Projectile.Center, new Color(158, 90, 255), 12, 4.6f);
        }

        if (Projectile.owner == Main.myPlayer)
        {
            Player owner = Main.player[Projectile.owner];
            if (!owner.active || owner.dead)
            {
                Projectile.Kill();
                return;
            }
            owner.GetModPlayer<VeteransPlayer>().ActiveWarpRiftProj = Projectile.whoAmI;
        }

        // Gentle gravitational tug on non-boss foes every 6 ticks (server/SP authoritative)
        if (age % 6 == 0 && Main.netMode != NetmodeID.MultiplayerClient)
        {
            float pullR = PullRadius + Charges * 16f;
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (!VeteransUtil.CanTargetNpc(npc, allowDummy: false) || npc.boss || npc.knockBackResist <= 0.05f)
                    continue;
                Vector2 delta = Projectile.Center - npc.Center;
                float dist = delta.Length();
                if (dist > 20f && dist <= pullR && Collision.CanHitLine(Projectile.Center, 2, 2, npc.position, npc.width, npc.height))
                {
                    npc.velocity = Vector2.Lerp(npc.velocity, (delta / dist) * (3.6f + Charges * 0.5f) * npc.knockBackResist, 0.22f);
                    npc.netUpdate = true;
                }
            }
        }

        if (!Main.dedServ)
        {
            float flash = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.58f * flash, 0.34f * flash, 0.96f * flash);
            if (age % (BattleEffects.Reduced ? 8 : 4) == 0)
            {
                Vector2 off = Main.rand.NextVector2CircularEdge(48f, 48f);
                ArsenalFx.DirectionalSparks(Projectile.Center + off, -off, DustID.PurpleTorch, 1, 2.8f, 0.35f, 1.0f);
            }
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 0.62f + Charges * 0.14f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.ShadowFlame, 240);
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ)
        {
            BattleEffects.Play("Warp", Projectile.Center, 0.68f, 0.14f, 3);
            BattleEffects.Burst(Projectile.Center, new Color(148, 247, 255), 14 + Charges * 3, 5.8f);
            BattleEffects.Kick(Projectile.Center, 2.6f + Charges * 0.6f);
        }

        // Collapse Nova: release 2 + Charges homing cyan-violet warp shards (owner only!)
        if (Projectile.owner != Main.myPlayer) return;
        int count = 2 + Charges;
        int shardDmg = Math.Max(1, (int)(Projectile.damage * (0.72f + Charges * 0.10f)));
        for (int i = 0; i < count; i++)
        {
            float a = MathHelper.TwoPi * i / count + 0.3f;
            Vector2 vel = a.ToRotationVector2() * 9.5f;
            Projectile.NewProjectile(
                Projectile.GetSource_Death(),
                Projectile.Center,
                vel,
                ModContent.ProjectileType<VeteransWarpShardProj>(),
                shardDmg,
                3f,
                Projectile.owner
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;

        Vector2 c = ArsenalFx.Snap2(Projectile.Center);
        float fade = Math.Clamp(Projectile.timeLeft / 18f, 0f, 1f);
        float t = Projectile.localAI[0] * 0.055f;
        float flash = BattleEffects.Flash;
        int charges = Charges;

        Color abyss = new(26, 11, 51);
        Color violet = new(158, 90, 255);
        Color eye = new(148, 247, 255);

        float r = 24f + charges * 4f + 3f * MathF.Sin(t * 2.2f);
        // Rotating octagonal pixel rune-frame
        ArsenalFx.ShockRing(c, r + 10f, abyss, violet, 4f, 8, fade * 0.88f);
        ArsenalFx.ShockRing(c, r * 0.55f, abyss, eye, 2f, 6, fade * flash);
        ArsenalFx.PixelRect(c, 8f, 8f, t, abyss * fade);
        ArsenalFx.PixelRect(c, 4f, 4f, -t, eye * (fade * flash));

        // Subtle outer damage-radius indicator ticks
        float outerR = DamageRadius + charges * 12f;
        for (int i = 0; i < 6; i++)
        {
            float a = t * 0.5f + i * MathHelper.TwoPi / 6f;
            Vector2 p = c + a.ToRotationVector2() * outerR;
            ArsenalFx.PixelRect(p, 4f, 4f, a, violet * (0.55f * fade));
        }

        // 3 orbiting charge diamonds (lit bright cyan when supercharged by LMB Warp bolts)
        for (int i = 0; i < 3; i++)
        {
            float a = -t * 1.4f + i * (MathHelper.TwoPi / 3f);
            Vector2 orb = c + a.ToRotationVector2() * (r + 18f);
            bool lit = i < charges;
            ArsenalFx.PixelRect(orb, lit ? 10f : 6f, lit ? 10f : 6f, MathHelper.PiOver4, abyss * fade);
            ArsenalFx.PixelRect(orb, lit ? 6f : 2f, lit ? 6f : 2f, MathHelper.PiOver4, (lit ? eye : violet) * (fade * (lit ? flash : 0.6f)));
        }

        return false;
    }
}

public sealed class VeteransWarpShardProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    public override void SetStaticDefaults() => BattleEffects.History(Type, 7);

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 66;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.ArmorPenetration = 18;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        Projectile.rotation = Projectile.velocity.ToRotation();

        if (Projectile.localAI[0] > 7f && Projectile.localAI[0] % 3f == 0f)
        {
            int target = VeteransUtil.FindNearestNpc(Projectile.Center, 420f, requireLos: true);
            if (target >= 0)
            {
                Vector2 desired = Projectile.DirectionTo(Main.npc[target].Center) * 14.5f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.28f);
            }
        }

        if (!Main.dedServ)
        {
            float flash = BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.35f * flash, 0.72f * flash, 0.96f * flash);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.ShadowFlame, 210);
        if (!Main.dedServ)
            ArsenalFx.DirectionalSparks(target.Center, Projectile.velocity, DustID.IceTorch, 5, 4.0f, 0.7f, 1.0f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 c = ArsenalFx.Snap2(Projectile.Center);
        BattleEffects.Trail(Projectile, new Color(158, 90, 255), 6f);
        ArsenalFx.PixelRect(c, 8f, 8f, Projectile.rotation + MathHelper.PiOver4, new Color(26, 11, 51));
        ArsenalFx.PixelRect(c, 4f, 4f, Projectile.rotation + MathHelper.PiOver4, new Color(148, 247, 255) * BattleEffects.Flash);
        return false;
    }
}
