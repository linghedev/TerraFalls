using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;

using Warhammer40kMod.Common.Ascension;

namespace Warhammer40kMod.Content.Trophies;

/// <summary>
/// Chapter A (Vigil) signature psychic weapon.
/// Left-click fires a piercing psychic lance that refracts off active Vigil Mirrors with secondary aiming;
/// two mirrors triangulate into a staggered convergent crossfire.
/// Right-click deploys or repositions up to 2 crystalline Vigil Mirrors without wasting mana on blocked clicks.
/// </summary>
public sealed class VigilPrism : ModItem
{
    public const int MaxMirrors = 2;
    public const float MaxMirrorDeployRange = 540f;
    public const float PrimaryBeamRange = 640f;
    public const float SecondaryBeamRange = 720f;
    public const float MirrorRelayRange = 620f;

    private const float SingleMirrorShotCap = 1.45f;
    private const float DualMirrorShotCap = 1.80f;

    public override string Texture => ArmorySprites.WeaponPath(108);

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        Item.staff[Type] = true;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.damage = 108;
        Item.DamageType = DamageClass.Magic;
        Item.mana = 12;
        Item.width = 52;
        Item.height = 52;
        Item.useTime = 22;
        Item.useAnimation = 22;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.knockBack = 4.5f;
        Item.ArmorPenetration = 18;
        Item.value = Item.sellPrice(gold: 8, silver: 50);
        Item.rare = ItemRarityID.Yellow;
        Item.UseSound = null;
        Item.autoReuse = true;
        Item.shoot = ModContent.ProjectileType<VigilBeamProj>();
        Item.shootSpeed = 16f;
    }

    public override bool AltFunctionUse(Player player) => CanDeployMirror(player, out _);

    public override float UseTimeMultiplier(Player player) =>
        player.altFunctionUse == 2 ? 0.45f : 1f;

    public override float UseAnimationMultiplier(Player player) =>
        player.altFunctionUse == 2 ? 0.45f : 1f;

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2)
            mult *= 0.84f;
    }

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && !CanDeployMirror(player, out _))
            return false;

        return base.CanUseItem(player);
    }

    private static bool CanDeployMirror(Player player, out Vector2 spot)
    {
        spot = player.MountedCenter;
        var state = player.GetModPlayer<TrophyPlayer>();
        if (state.VigilMirrorCooldown > 0)
            return false;

        if (player.whoAmI != Main.myPlayer)
            return true;

        if (!TryResolveMirrorSpot(player, Main.MouseWorld, out spot))
            return false;

        // Prevent accidental double-click / held-RMB mana waste on an existing fresh anchor
        if (HasFreshMirrorNear(player, spot, 34f))
            return false;

        return true;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var state = player.GetModPlayer<TrophyPlayer>();

        if (player.altFunctionUse == 2)
        {
            if (!TryResolveMirrorSpot(player, Main.MouseWorld, out Vector2 spot))
                return false;

            EnforceMirrorCap(player, MaxMirrors - 1);
            state.MirrorSerial++;
            state.VigilMirrorCooldown = 14;
            state.VigilCastFlash = 8;

            Projectile.NewProjectile(
                source,
                spot,
                Vector2.Zero,
                ModContent.ProjectileType<VigilMirrorProj>(),
                0,
                0f,
                player.whoAmI,
                state.MirrorSerial,
                14f
            );

            BattleEffects.Play("Blink", spot, 0.58f, 0.08f, 2);
            BattleEffects.Burst(spot, TrophyArt.VigilCyan, 10, 4.4f);
            return false;
        }

        Vector2 aimDir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = player.MountedCenter + aimDir * 42f;
        if (!Collision.CanHitLine(player.MountedCenter, 2, 2, muzzle, 2, 2))
            muzzle = player.MountedCenter + aimDir * 12f;

        state.VigilCastFlash = 6;
        int shotId = ++state.VigilShotSerial;
        Vector2 primaryEnd = Targeting.End(muzzle, aimDir, PrimaryBeamRange);

        // Check if player aimed through or near one of their active Vigil Mirrors
        Projectile mirrorA = FindHitMirror(player, muzzle, primaryEnd, aimDir, Main.MouseWorld);

        if (mirrorA == null)
        {
            float directLen = MathF.Max(16f, muzzle.Distance(primaryEnd));
            SpawnBeam(source, muzzle, aimDir, directLen, damage, knockback, player.whoAmI,
                bounceDepth: 0, delayTicks: 0, shotId, beamMult: 1.00f, shotCap: 1.00f);
            BattleEffects.Play("Las", muzzle, 0.55f, 0.14f, 3);
            BattleEffects.Kick(muzzle, 1.5f);
            return false;
        }

        // Check for second mirror eligible for crossfire triangulation
        Projectile mirrorB = FindRelayMirror(player, mirrorA);
        bool dual = mirrorB != null;
        float shotCap = dual ? DualMirrorShotCap : SingleMirrorShotCap;

        // Primary segment snaps cleanly into Mirror A
        Vector2 toMirrorA = mirrorA.Center - muzzle;
        float distA = MathF.Max(16f, toMirrorA.Length());
        Vector2 dirToA = toMirrorA / distA;
        float primaryMult = dual ? 0.55f : 0.60f;
        SpawnBeam(source, muzzle, dirToA, distA, Math.Max(1, (int)(damage * primaryMult)), knockback * 0.70f,
            player.whoAmI, bounceDepth: 0, delayTicks: 0, shotId, primaryMult, shotCap);

        mirrorA.localAI[1] = 10f; // Brief anti-loop cooldown
        mirrorA.ai[1] = 16f;      // Visual refraction flare
        mirrorA.netUpdate = true;

        BattleEffects.Play("Las", muzzle, 0.50f, 0.18f, 3);
        BattleEffects.Kick(muzzle, 1.8f);

        // Compute secondary aim target (prefers hostile near cursor in LoS, falls back to cursor direction)
        Vector2 focalPoint = ResolveSecondaryTarget(mirrorA.Center, Main.MouseWorld, dirToA);
        Vector2 secDirA = (focalPoint - mirrorA.Center).SafeNormalize(dirToA);
        Vector2 secEndA = Targeting.End(mirrorA.Center, secDirA, SecondaryBeamRange);
        float secLenA = MathF.Max(20f, mirrorA.Center.Distance(secEndA));

        if (!dual)
        {
            // Single-mirror refraction: amplified turquoise-gold lance (single-target shot capped at 1.45x)
            const float refMult = 1.25f;
            int refDmg = Math.Max(1, (int)(damage * refMult));
            SpawnBeam(source, mirrorA.Center, secDirA, secLenA, refDmg, knockback * 1.15f,
                player.whoAmI, bounceDepth: 1, delayTicks: 1, shotId, refMult, shotCap);
            return false;
        }

        // Dual-mirror triangulation: Mirror A refracts + relays to Mirror B -> staggered convergent crossfire
        // Single-target combined damage from one shot is strictly capped at 1.80x
        const float refMultA = 0.80f;
        int refDmgA = Math.Max(1, (int)(damage * refMultA));
        SpawnBeam(source, mirrorA.Center, secDirA, secLenA, refDmgA, knockback * 1.00f,
            player.whoAmI, bounceDepth: 1, delayTicks: 1, shotId, refMultA, shotCap);

        // Cutting laser wire connecting Mirror A -> Mirror B (leaves budget for Mirror B's convergent climax)
        Vector2 linkDelta = mirrorB.Center - mirrorA.Center;
        float linkLen = MathF.Max(16f, linkDelta.Length());
        Vector2 linkDir = linkDelta / linkLen;
        const float linkMult = 0.40f;
        int linkDmg = Math.Max(1, (int)(damage * linkMult));
        SpawnBeam(source, mirrorA.Center, linkDir, linkLen, linkDmg, knockback * 0.45f,
            player.whoAmI, bounceDepth: 1, delayTicks: 2, shotId, linkMult, shotCap, isRelay: true);

        // Mirror B converges onto the same focal point (or best enemy near cursor in B's LoS) 5 ticks later
        Vector2 focalB = ResolveSecondaryTarget(mirrorB.Center, focalPoint, linkDir);
        Vector2 secDirB = (focalB - mirrorB.Center).SafeNormalize(secDirA);
        Vector2 secEndB = Targeting.End(mirrorB.Center, secDirB, SecondaryBeamRange);
        float secLenB = MathF.Max(20f, mirrorB.Center.Distance(secEndB));

        const float convMult = 0.85f;
        int convDmg = Math.Max(1, (int)(damage * convMult));
        SpawnBeam(source, mirrorB.Center, secDirB, secLenB, convDmg, knockback * 1.25f,
            player.whoAmI, bounceDepth: 2, delayTicks: 5, shotId, convMult, shotCap);

        mirrorB.localAI[1] = 10f;
        mirrorB.ai[1] = 20f;
        mirrorB.netUpdate = true;
        return false;
    }

    private static void SpawnBeam(
        EntitySource_ItemUse_WithAmmo source, Vector2 origin, Vector2 dir, float length,
        int damage, float knockback, int owner, int bounceDepth, int delayTicks,
        int shotId, float beamMult, float shotCap, bool isRelay = false)
    {
        int idx = Projectile.NewProjectile(
            source,
            origin,
            dir,
            ModContent.ProjectileType<VigilBeamProj>(),
            damage,
            knockback,
            owner,
            length,
            bounceDepth,
            delayTicks
        );
        if (idx >= 0 && idx < Main.maxProjectiles && Main.projectile[idx].ModProjectile is VigilBeamProj beam)
        {
            beam.ShotId = shotId;
            beam.BeamMult = beamMult;
            beam.ShotCap = shotCap;
            beam.IsRelay = isRelay;
        }
    }

    internal static bool TryResolveMirrorSpot(Player player, Vector2 cursor, out Vector2 spot)
    {
        Vector2 origin = player.MountedCenter;
        Vector2 delta = cursor - origin;
        float dist = delta.Length();
        if (dist < 28f)
        {
            spot = origin;
            return false;
        }

        Vector2 dir = delta / dist;
        float clamped = MathF.Min(dist, MaxMirrorDeployRange);
        Vector2 clipped = Targeting.End(origin, dir, clamped);
        if (origin.Distance(clipped) < 28f)
        {
            spot = origin;
            return false;
        }

        // Pull back slightly from wall face so the floating prism sits cleanly in open space
        spot = clipped;
        if (Collision.SolidCollision(spot - new Vector2(8f, 8f), 16, 16))
            spot -= dir * 14f;

        if (origin.Distance(spot) < 24f || Collision.SolidCollision(spot - new Vector2(6f, 6f), 12, 12))
            return false;

        return true;
    }

    internal static int CountActiveMirrors(Player player)
    {
        int type = ModContent.ProjectileType<VigilMirrorProj>();
        int count = 0;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner == player.whoAmI && p.type == type)
                count++;
        }
        return count;
    }

    private static bool HasFreshMirrorNear(Player player, Vector2 spot, float radius)
    {
        int type = ModContent.ProjectileType<VigilMirrorProj>();
        float rSq = radius * radius;
        Projectile newest = null;
        float bestSerial = float.MinValue;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != player.whoAmI || p.type != type) continue;
            if (p.ai[0] > bestSerial)
            {
                bestSerial = p.ai[0];
                newest = p;
            }
            if (p.timeLeft > 300 && p.Center.DistanceSQ(spot) < rSq)
                return true;
        }
        return newest != null && newest.Center.DistanceSQ(spot) < rSq;
    }

    private static void EnforceMirrorCap(Player player, int maxRemaining)
    {
        int type = ModContent.ProjectileType<VigilMirrorProj>();
        List<Projectile> mirrors = new();
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner == player.whoAmI && p.type == type)
                mirrors.Add(p);
        }

        mirrors.Sort((a, b) => a.ai[0].CompareTo(b.ai[0]));
        while (mirrors.Count > maxRemaining)
        {
            Projectile oldest = mirrors[0];
            mirrors.RemoveAt(0);
            oldest.Kill();
        }
    }

    private static Projectile FindHitMirror(Player player, Vector2 start, Vector2 end, Vector2 aimDir, Vector2 cursor)
    {
        int type = ModContent.ProjectileType<VigilMirrorProj>();
        Projectile best = null;
        float bestScore = float.MaxValue;

        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != player.whoAmI || p.type != type) continue;
            if (p.localAI[1] > 0f) continue;

            Vector2 toMirror = p.Center - start;
            float distFromStart = toMirror.Length();
            if (distFromStart < 20f || distFromStart > PrimaryBeamRange) continue;

            // Keep mirror snap strictly in front of the player's aim so mirrors never hijack off-axis shots
            if (Vector2.Dot(toMirror / distFromStart, aimDir) < 0.25f) continue;
            if (!Collision.CanHitLine(start, 2, 2, p.Center, 2, 2)) continue;

            float distFromRay = DistancePointToSegment(p.Center, start, end);
            float distFromCursor = p.Center.Distance(cursor);
            bool hitByRay = distFromRay <= 38f;
            bool snappedByCursor = distFromCursor <= 48f;
            if (!hitByRay && !snappedByCursor) continue;

            float score = hitByRay ? distFromRay : 38f + distFromCursor * 0.7f;
            if (score < bestScore)
            {
                bestScore = score;
                best = p;
            }
        }
        return best;
    }

    private static Projectile FindRelayMirror(Player player, Projectile mirrorA)
    {
        int type = ModContent.ProjectileType<VigilMirrorProj>();
        Projectile best = null;
        float bestDistSq = MirrorRelayRange * MirrorRelayRange;

        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.whoAmI == mirrorA.whoAmI || p.owner != player.whoAmI || p.type != type) continue;
            if (p.localAI[1] > 0f) continue;

            float dSq = mirrorA.Center.DistanceSQ(p.Center);
            if (dSq > bestDistSq || dSq < 32f * 32f) continue;
            if (!Collision.CanHitLine(mirrorA.Center, 2, 2, p.Center, 2, 2)) continue;

            bestDistSq = dSq;
            best = p;
        }
        return best;
    }

    private static Vector2 ResolveSecondaryTarget(Vector2 mirrorPos, Vector2 cursor, Vector2 fallbackDir)
    {
        // Prefer an enemy close to the player's cursor (secondary aiming assist without hijacking aim)
        int bestNpc = -1;
        float bestScore = float.MaxValue;
        int bestDummy = -1;
        float bestDummyScore = float.MaxValue;
        bool cursorOnMirror = mirrorPos.DistanceSQ(cursor) < 52f * 52f;

        foreach (NPC n in Main.ActiveNPCs)
        {
            bool isDummy = n.type == NPCID.TargetDummy && !n.friendly;
            if (!isDummy && (!n.CanBeChasedBy() || n.friendly || n.immortal)) continue;
            float distMirror = mirrorPos.Distance(n.Center);
            if (distMirror > SecondaryBeamRange || distMirror < 14f) continue;

            float distCursor = n.Center.Distance(cursor);
            if (!cursorOnMirror && distCursor > 260f) continue;
            if (!Collision.CanHitLine(mirrorPos, 2, 2, n.position, n.width, n.height)) continue;

            float score = cursorOnMirror ? distMirror : distCursor * 1.45f + distMirror * 0.25f;
            if (isDummy)
            {
                if (score < bestDummyScore)
                {
                    bestDummyScore = score;
                    bestDummy = n.whoAmI;
                }
            }
            else if (score < bestScore)
            {
                bestScore = score;
                bestNpc = n.whoAmI;
            }
        }

        if (bestNpc >= 0)
            return Main.npc[bestNpc].Center;
        if (bestDummy >= 0)
            return Main.npc[bestDummy].Center;

        if (!cursorOnMirror)
            return cursor;

        return mirrorPos + fallbackDir * 240f;
    }

    private static float DistancePointToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq < 0.001f) return point.Distance(a);
        float t = Math.Clamp(Vector2.Dot(point - a, ab) / lenSq, 0f, 1f);
        return point.Distance(a + ab * t);
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.gameMenu || Main.dedServ || !Main.LocalPlayer.active) return;
        int active = CountActiveMirrors(Main.LocalPlayer);
        tooltips.Add(new TooltipLine(Mod, "VigilMirrorStatus", Words.Text("Trophies.VigilStatus", active, MaxMirrors))
        {
            OverrideColor = active >= MaxMirrors ? TrophyArt.VigilGold : TrophyArt.VigilCyan
        });
    }

    public override bool PreDrawInInventory(
        SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor,
        Vector2 origin, float scale)
    {
        Vector2 center = TrophyArt.InventoryCenter(position, frame, origin, scale);
        TrophyArt.DrawVigilPrismIcon(spriteBatch, center, drawColor, 0f, scale);
        return false;
    }

    public override bool PreDrawInWorld(
        SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        TrophyArt.DrawVigilPrismIcon(spriteBatch, Item.Center - Main.screenPosition, lightColor, rotation, scale);
        return false;
    }
}

/// <summary>
/// Floating crystalline refraction node deployed by VigilPrism right-click.
/// Deals no passive contact damage; acts as a psychic lens for player-aimed beams.
/// ai[0]: monotonic serial ID for deterministic FIFO cap
/// ai[1]: visual refraction flare timer (0..20)
/// </summary>
public sealed class VigilMirrorProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/NPCs/Bosses/MirrorShard";

    public override void SetDefaults()
    {
        Projectile.width = 34;
        Projectile.height = 34;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 1080; // 18 seconds
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 1250f * 1250f)
        {
            Projectile.Kill();
            return;
        }

        Projectile.localAI[0]++;
        if (Projectile.localAI[1] > 0f)
            Projectile.localAI[1]--;
        if (Projectile.ai[1] > 0f)
            Projectile.ai[1] = MathF.Max(0f, Projectile.ai[1] - 1f);

        Projectile.velocity = Vector2.Zero;

        if (!Main.dedServ)
        {
            float flash = BattleEffects.Flash;
            float boost = Projectile.ai[1] > 0f ? 1.4f : 1f;
            Lighting.AddLight(Projectile.Center, 0.22f * boost * flash, 0.62f * boost * flash, 0.85f * boost * flash);

            if (Projectile.localAI[0] % (BattleEffects.Reduced ? 22 : 12) == 0)
            {
                ArsenalFx.DirectionalSparks(Projectile.Center, -Vector2.UnitY, DustID.IceTorch, 1, 1.5f, 1.2f, 0.85f);
            }
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ) return;
        BattleEffects.Burst(Projectile.Center, TrophyArt.VigilVioletMid, 8, 3.6f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;

        Texture2D tex = TrophyAssets.Ready(TrophyAssets.MirrorShardTex);
        if (tex == null) return false;

        float age = Projectile.localAI[0];
        float fade = MathHelper.Clamp(age / 10f, 0.2f, 1f) * MathHelper.Clamp(Projectile.timeLeft / 24f, 0f, 1f);
        float flare = Math.Clamp(Projectile.ai[1] / 16f, 0f, 1f);
        float flash = BattleEffects.Flash;
        float bob = MathF.Sin(age * 0.08f + Projectile.whoAmI) * 3f;
        Vector2 pos = ArsenalFx.Snap2(Projectile.Center + new Vector2(0f, bob));

        // Subtle alignment line for the local player when holding VigilPrism
        if (Projectile.owner == Main.myPlayer && Main.LocalPlayer.HeldItem?.ModItem is VigilPrism)
        {
            float distMouse = pos.Distance(Main.MouseWorld);
            if (distMouse <= 260f && distMouse >= 36f)
            {
                Vector2 aimDir = (Main.MouseWorld - pos).SafeNormalize(Vector2.UnitX);
                Vector2 hintEnd = pos + aimDir * MathF.Min(92f, distMouse - 18f);
                ArsenalFx.PixelLine(pos + aimDir * 20f, hintEnd, TrophyArt.VigilCyan * (0.28f * fade), 2f);
            }
        }

        // Rotating 2x2 outer prism diamond brackets
        float spin = age * 0.03f;
        float br = 22f + flare * 8f;
        Color bracketCol = (flare > 0.25f ? TrophyArt.VigilGold : TrophyArt.VigilCyan) * (fade * (0.72f + 0.28f * flash));
        for (int i = 0; i < 4; i++)
        {
            float a = spin + i * MathHelper.PiOver2;
            Vector2 corner = pos + a.ToRotationVector2() * br;
            ArsenalFx.PixelRect(corner, 6f, 6f, 0f, TrophyArt.InkDark * (0.85f * fade));
            ArsenalFx.PixelRect(corner, 2f, 2f, 0f, bracketCol);
        }

        // Core MirrorShard sprite with subtle imperial-cyan refraction tint
        float scale = (0.82f + 0.14f * flare) * MathHelper.Clamp(age / 8f, 0.45f, 1f);
        Color tint = Color.Lerp(Color.White, flare > 0.2f ? TrophyArt.VigilGold : TrophyArt.VigilCyan, 0.22f + 0.35f * flare) * fade;
        Main.EntitySpriteDraw(
            tex,
            pos - Main.screenPosition,
            null,
            tint,
            MathF.Sin(age * 0.05f) * 0.08f,
            tex.Size() * 0.5f,
            scale,
            SpriteEffects.None,
            0f
        );

        // Refracting pulse ring on beam bounce
        if (flare > 0.05f)
        {
            ArsenalFx.ShockRing(pos, 18f + (1f - flare) * 24f, TrophyArt.VigilGold, TrophyArt.VigilCore, 2f, 12, flare * fade);
        }

        return false;
    }
}

/// <summary>
/// Single-tick authoritative psychic prism lance synced via standard Projectile.ai[0..2].
/// ai[0]: exact beam length in world pixels (terrain-clipped on owner)
/// ai[1]: bounceDepth (0 = primary, 1 = refracted, 2 = dual-mirror convergent crossfire)
/// ai[2]: ignition delay ticks (0..6) for staggered crossfire cadence
/// </summary>
public sealed class VigilBeamProj : ModProjectile
{
    private const int ActiveVisualTicks = 13;

    public override string Texture => "Warhammer40kMod/Content/Projectiles/PlasmaBoltProjectile";

    private float BeamLength => MathF.Max(16f, Projectile.ai[0]);
    private int BounceDepth => Math.Clamp((int)Projectile.ai[1], 0, 2);
    private int DelayTicks => Math.Clamp((int)Projectile.ai[2], 0, 10);
    private int Age => (int)Projectile.localAI[0];
    private Vector2 Aim => Projectile.velocity.SafeNormalize(Vector2.UnitX);
    private Vector2 End => Projectile.Center + Aim * BeamLength;

    // Owner-local anti-stacking budget metadata (friendly projectile hit math is owner-authoritative)
    internal int ShotId;
    internal float BeamMult = 1f;
    internal float ShotCap = 1.80f;
    internal bool IsRelay;
    private float _pendingAppliedMult;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 28;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => Age == DelayTicks + 1 ? null : false;

    public override bool? CanHitNPC(NPC target)
    {
        if (Projectile.owner != Main.myPlayer || ShotId <= 0 || BeamMult <= 0f)
            return null;

        float cap = IsRelay ? MathF.Min(ShotCap, 1.45f) : ShotCap;
        var state = Main.player[Projectile.owner].GetModPlayer<TrophyPlayer>();
        float remaining = state.GetVigilShotRemaining(ShotId, target.whoAmI, cap);
        return remaining >= 0.12f ? null : false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        _pendingAppliedMult = BeamMult;
        if (Projectile.owner != Main.myPlayer || ShotId <= 0 || BeamMult <= 0f)
            return;

        float cap = IsRelay ? MathF.Min(ShotCap, 1.45f) : ShotCap;
        var state = Main.player[Projectile.owner].GetModPlayer<TrophyPlayer>();
        float remaining = state.GetVigilShotRemaining(ShotId, target.whoAmI, cap);
        if (remaining < BeamMult)
        {
            float scale = Math.Clamp(remaining / BeamMult, 0.01f, 1f);
            modifiers.SourceDamage *= scale;
            _pendingAppliedMult = remaining;
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Age != DelayTicks + 1) return false;
        float width = 12f + BounceDepth * 4f;
        return Targeting.Hits(targetHitbox, Projectile.Center, End, width);
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        int age = Age;
        int fireTick = DelayTicks + 1;

        if (age == fireTick)
        {
            Projectile.ArmorPenetration = 18 + BounceDepth * 6;
            Projectile.timeLeft = ActiveVisualTicks;

            if (BounceDepth == 1)
            {
                BattleEffects.Play("Split", Projectile.Center, 0.50f, 0.16f, 3);
            }
            else if (BounceDepth >= 2)
            {
                BattleEffects.Play("Warp", Projectile.Center, 0.56f, 0.20f, 3);
                BattleEffects.Kick(End, 2.4f);
            }

            if (!Main.dedServ)
            {
                int dust = BounceDepth >= 2 ? DustID.GoldFlame : BounceDepth == 1 ? DustID.IceTorch : DustID.PurpleTorch;
                ArsenalFx.DirectionalSparks(End, -Aim, dust, 6 + BounceDepth * 2, 4.6f, 0.9f, 1.05f);
            }
        }

        if (!Main.dedServ && age >= fireTick && age <= fireTick + 4)
        {
            float flash = BattleEffects.Flash;
            Vector3 rgb = BounceDepth >= 2 ? new Vector3(0.95f, 0.80f, 0.35f)
                : BounceDepth == 1 ? new Vector3(0.30f, 0.85f, 0.98f)
                : new Vector3(0.55f, 0.32f, 0.88f);
            for (float d = 0f; d <= BeamLength; d += 72f)
                Lighting.AddLight(Projectile.Center + Aim * d, rgb * (0.55f * flash));
        }

        if (age > DelayTicks + ActiveVisualTicks)
            Projectile.Kill();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Projectile.owner == Main.myPlayer && ShotId > 0 && _pendingAppliedMult > 0f)
        {
            Main.player[Projectile.owner].GetModPlayer<TrophyPlayer>()
                .RecordVigilShotUsage(ShotId, target.whoAmI, _pendingAppliedMult);
        }

        target.AddBuff(BuffID.ShadowFlame, 180 + BounceDepth * 60);
        if (!Main.dedServ)
        {
            int dust = BounceDepth >= 2 ? DustID.GoldFlame : DustID.IceTorch;
            ArsenalFx.DirectionalSparks(target.Center, Aim, dust, 6 + BounceDepth * 2, 5.2f, 0.7f, 1.1f);
            BattleEffects.Kick(target.Center, 1.2f + BounceDepth * 0.8f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || Age <= DelayTicks) return false;
        int activeAge = Age - DelayTicks;
        float progress = Math.Clamp(activeAge / (float)ActiveVisualTicks, 0f, 1f);
        float fade = Math.Clamp(Projectile.timeLeft / (float)ActiveVisualTicks, 0f, 1f);
        TrophyArt.DrawVigilBeam(Projectile.Center, End, BounceDepth, progress, fade, Projectile.whoAmI * 31);
        return false;
    }
}
