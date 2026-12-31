using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Common.Ascension;

// =============================================================================
// SealWeapon64..69 — Early Hardmode through Endgame Psyker Weapons
// =============================================================================

/// <summary>
/// SealWeapon64 — Sandglass of Echoed Seconds (Early Hardmode Chronomancy).
/// LMB: Fires Chrono-Needles; every 2nd shot suspends a frozen Second-Echo diamond (max 4).
/// RMB: First cast plants a Temporal Anchor at your feet & replays all Second-Echoes toward cursor!
///      Second cast (while Anchor active & >48px away) REWINDS the player back to the Anchor (safe blink + i-frames),
///      shattering time at both departure and arrival while replaying all Second-Echoes!
/// </summary>
public sealed class SealWeapon64 : CanticlesWeapon
{
    public override int WeaponIndex => 64;
    public override Color AccentColor(CanticlesPlayer st) => CanticlesArt.ChronoTeal;

    public override void SetDefaults() =>
        InitPsyker(56, 13, 21, 3.6f, 15, ItemRarityID.LightRed, 4, 80, ModContent.ProjectileType<CanticlesChronoNeedleProj>(), 16f);

    public override bool AltFunctionUse(Player player) => CanCastAlt(player);

    public override float UseTimeMultiplier(Player player) => player.altFunctionUse == 2 ? 0.65f : 1f;
    public override float UseAnimationMultiplier(Player player) => player.altFunctionUse == 2 ? 0.65f : 1f;

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2)
            mult *= 1.22f;
    }

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && !CanCastAlt(player))
            return false;
        return base.CanUseItem(player);
    }

    private static bool CanCastAlt(Player player)
    {
        var st = player.GetModPlayer<CanticlesPlayer>();
        if (st.AltCooldown > 0) return false;
        if (player.whoAmI != Main.myPlayer) return true;

        int anchorType = ModContent.ProjectileType<CanticlesChronoAnchorProj>();
        int echoType = ModContent.ProjectileType<CanticlesSecondEchoProj>();
        int anchors = CanticlesHelpers.CountOwned(player, anchorType);
        if (anchors == 0)
            return true; // Drop Temporal Anchor

        Projectile anchor = CanticlesHelpers.FindClosestOwned(player, anchorType, player.Center, 920f);
        if (anchor != null && st.ChronoRewindCooldown <= 0 && player.Distance(anchor.Center) > 48f
            && CanticlesHelpers.TryFindSafePlayerCenter(player, anchor.Center, out _))
            return true; // Rewind to Anchor

        return CanticlesHelpers.CountOwned(player, echoType) > 0; // Replay echoes only
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var st = player.GetModPlayer<CanticlesPlayer>();
        st.CastFlashTicks = 7;

        if (player.altFunctionUse == 2)
        {
            st.AltCooldown = 22;
            int anchorType = ModContent.ProjectileType<CanticlesChronoAnchorProj>();
            int echoType = ModContent.ProjectileType<CanticlesSecondEchoProj>();
            int shotId = st.NextShotId();

            // Replay all frozen Second-Echoes toward the cursor!
            List<Projectile> echoes = CanticlesHelpers.CollectOwnedSorted(player, echoType);
            for (int i = 0; i < echoes.Count; i++)
            {
                Vector2 pt = echoes[i].Center;
                echoes[i].Kill();
                Vector2 dir = (Main.MouseWorld - pt).SafeNormalize(Vector2.UnitX * player.direction);
                Projectile.NewProjectile(source, pt, dir * 18.5f, type, (int)(damage * 0.92f),
                    knockback * 0.8f, player.whoAmI, 1f); // ai[0] = 1 -> replayed golden chrono-shard (does not re-drop echo)
            }

            Projectile anchor = CanticlesHelpers.FindClosestOwned(player, anchorType, player.Center, 920f);
            if (anchor == null)
            {
                // Drop new Temporal Anchor at player feet
                CanticlesHelpers.EnforceCap(player, anchorType, 0);
                Projectile.NewProjectile(source, player.Center, Vector2.Zero, anchorType, 0, 0f, player.whoAmI, st.NextSerial());
                BattleEffects.Play("Lock", player.Center, 0.60f, 0.16f, 2);
                BattleEffects.Burst(player.Center, CanticlesArt.ChronoTeal, 12, 4.2f);
                return false;
            }

            if (st.ChronoRewindCooldown <= 0 && player.Distance(anchor.Center) > 48f)
            {
                Vector2 depart = player.Center;
                Vector2 arrive = anchor.Center;
                if (CanticlesHelpers.SafeTeleportPlayer(player, arrive, immuneTicks: 18, exitVelocity: new Vector2(0f, -2.5f)))
                {
                    st.ChronoRewindCooldown = 90;
                    anchor.Kill();
                    CanticlesHelpers.SpawnBurst(source, player, depart, (int)(damage * 1.15f), knockback * 1.1f,
                        style: 6, radius: 82f, delayTicks: 0, shotId: shotId, mult: 0.95f, cap: 1.75f);
                    CanticlesHelpers.SpawnBurst(source, player, player.Center, (int)(damage * 1.15f), knockback * 1.1f,
                        style: 6, radius: 82f, delayTicks: 2, shotId: shotId, mult: 0.95f, cap: 1.75f);
                    BattleEffects.Play("Blink", player.Center, 0.70f, 0.22f, 3);
                    BattleEffects.Kick(player.Center, 2.5f);
                    return false;
                }
            }

            BattleEffects.Play("Split", player.Center, 0.56f, 0.18f, 2);
            return false;
        }

        Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = CanticlesHelpers.SafeMuzzle(player, aim, 30f);
        bool dropEcho = (++st.ChronoShotParity % 2) == 0;
        Projectile.NewProjectile(source, muzzle, aim * 16f, type, damage, knockback, player.whoAmI, dropEcho ? 2f : 0f);
        BattleEffects.Play("Las", muzzle, 0.45f, 0.22f, 3);
        return false;
    }

    protected override string LiveStatusText(Player player, CanticlesPlayer st)
    {
        int echoes = CanticlesHelpers.CountOwned(player, ModContent.ProjectileType<CanticlesSecondEchoProj>());
        bool anchored = CanticlesHelpers.CountOwned(player, ModContent.ProjectileType<CanticlesChronoAnchorProj>()) > 0;
        string stateTxt = Words.Text(anchored ? "Ascension.Canticles.Anchored" : "Ascension.Canticles.NoAnchor");
        return Words.Text("Ascension.Canticles.Status64", stateTxt, echoes, 4);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<NecrodermisShard>(8)
            .AddIngredient(ItemID.SoulofLight, 8)
            .AddIngredient(ItemID.Glass, 12)
            .AddIngredient(ItemID.CrystalShard, 10)
            .AddTile<ImperialForge>()
            .Register();
    }
}

/// <summary>
/// SealWeapon65 — Abjuration Crook of Null (Early-Mid Hardmode Sanctic Anti-Warp Weapon).
/// LMB: Fires a Sanctic Null-Bolt (+25% bonus vs Chaos Daemons/Bosses). Passing through your Abjuration Ward
///      supercharges it into a wide Purge Lance that ruptures on impact!
/// RMB: Deploys/shifts an Abjuration Ward Dome (grants Aegis buff inside & dampens non-boss hostile projectiles);
///      or tapping RMB directly on your Ward shatters it in an Abjuration Nova & refunds 12 mana!
/// </summary>
public sealed class SealWeapon65 : CanticlesWeapon
{
    public override int WeaponIndex => 65;
    public override Color AccentColor(CanticlesPlayer st) => CanticlesArt.NullIvory;

    public override void SetDefaults() =>
        InitPsyker(59, 12, 23, 4.4f, 18, ItemRarityID.LightRed, 5, 20, ModContent.ProjectileType<CanticlesNullBoltProj>(), 16.5f);

    public override bool AltFunctionUse(Player player) => CanCastAlt(player);

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2)
            mult *= 1.25f;
    }

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && !CanCastAlt(player))
            return false;
        return base.CanUseItem(player);
    }

    private static bool CanCastAlt(Player player)
    {
        var st = player.GetModPlayer<CanticlesPlayer>();
        if (st.WardCooldown > 0) return false;
        if (player.whoAmI != Main.myPlayer) return true;

        Projectile ward = CanticlesHelpers.FindClosestOwned(player, ModContent.ProjectileType<CanticlesNullWardProj>(), Main.MouseWorld, 64f);
        if (ward != null) return true;
        return CanticlesHelpers.TryResolveOpenSpot(player, Main.MouseWorld, 24f, 480f, out _);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var st = player.GetModPlayer<CanticlesPlayer>();
        st.CastFlashTicks = 7;

        if (player.altFunctionUse == 2)
        {
            st.WardCooldown = 26;
            int wardType = ModContent.ProjectileType<CanticlesNullWardProj>();
            Projectile nearWard = CanticlesHelpers.FindClosestOwned(player, wardType, Main.MouseWorld, 64f);

            if (nearWard != null)
            {
                Vector2 pt = nearWard.Center;
                nearWard.Kill();
                CanticlesHelpers.SpawnBurst(source, player, pt, (int)(damage * 1.45f), knockback * 1.8f,
                    style: 7, radius: 108f);
                player.statMana = Math.Min(player.statManaMax2, player.statMana + 12);
                player.ManaEffect(12);
                BattleEffects.Play("Shield", pt, 0.72f, 0.16f, 3);
                BattleEffects.Kick(pt, 2.8f);
                return false;
            }

            if (!CanticlesHelpers.TryResolveOpenSpot(player, Main.MouseWorld, 24f, 480f, out Vector2 spot))
                return false;

            CanticlesHelpers.EnforceCap(player, wardType, 0);
            Projectile.NewProjectile(source, spot, Vector2.Zero, wardType, 0, 0f, player.whoAmI, st.NextSerial());
            BattleEffects.Play("Shield", spot, 0.62f, -0.05f, 2);
            BattleEffects.Burst(spot, CanticlesArt.NullIvory, 10, 4.0f);
            return false;
        }

        Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = CanticlesHelpers.SafeMuzzle(player, aim, 34f);
        Projectile.NewProjectile(source, muzzle, aim * 16.5f, type, damage, knockback, player.whoAmI, 0f);
        BattleEffects.Play("Gauss", muzzle, 0.50f, 0.18f, 3);
        return false;
    }

    protected override string LiveStatusText(Player player, CanticlesPlayer st)
    {
        bool wardUp = CanticlesHelpers.CountOwned(player, ModContent.ProjectileType<CanticlesNullWardProj>()) > 0;
        return Words.Text("Ascension.Canticles.Status65",
            Words.Text(wardUp ? "Ascension.Canticles.WardActive" : "Ascension.Canticles.WardNone"));
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(8)
            .AddIngredient<RiftSeal>(1)
            .AddIngredient<DynastySigil>(1)
            .AddIngredient(ItemID.SoulofSight, 4)
            .AddTile<ImperialForge>()
            .Register();
    }
}

/// <summary>
/// SealWeapon66 — Fulmination Rod of Tempest (Post-Mech Electromancy).
/// LMB: Snaps a hitscan Jagged Lightning Arc; aiming near any deployed Storm Pylon conducts through your entire
///      Pylon network and arcs onto nearby foes (capped per shot for fair boss balance).
/// RMB: Stakes a floating Storm Pylon (max 3, FIFO). Tapping RMB on an existing Pylon with >=2 Pylons active
///      overcharges the entire Pylon Grid into cutting Tempest Rails and detonates the oldest Pylon!
/// </summary>
public sealed class SealWeapon66 : CanticlesWeapon
{
    public override int WeaponIndex => 66;
    public override Color AccentColor(CanticlesPlayer st) => CanticlesArt.StormBlue;

    public override void SetDefaults() =>
        InitPsyker(74, 13, 20, 4.0f, 18, ItemRarityID.Pink, 6, 40, ModContent.ProjectileType<CanticlesArcBeamProj>(), 16f);

    public override bool AltFunctionUse(Player player) => CanCastAlt(player);

    public override float UseTimeMultiplier(Player player) => player.altFunctionUse == 2 ? 0.65f : 1f;
    public override float UseAnimationMultiplier(Player player) => player.altFunctionUse == 2 ? 0.65f : 1f;

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2)
            mult *= 1.15f;
    }

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && !CanCastAlt(player))
            return false;
        return base.CanUseItem(player);
    }

    private static bool CanCastAlt(Player player)
    {
        var st = player.GetModPlayer<CanticlesPlayer>();
        if (st.AltCooldown > 0) return false;
        if (player.whoAmI != Main.myPlayer) return true;

        int pylonType = ModContent.ProjectileType<CanticlesStormPylonProj>();
        Projectile near = CanticlesHelpers.FindClosestOwned(player, pylonType, Main.MouseWorld, 62f);
        if (near != null && CanticlesHelpers.CountOwned(player, pylonType) >= 2 && st.PylonOverchargeCooldown <= 0)
            return true;

        if (!CanticlesHelpers.TryResolveOpenSpot(player, Main.MouseWorld, 30f, 520f, out Vector2 spot))
            return false;
        return CanticlesHelpers.FindClosestOwned(player, pylonType, spot, 36f) == null;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var st = player.GetModPlayer<CanticlesPlayer>();
        st.CastFlashTicks = 7;
        int pylonType = ModContent.ProjectileType<CanticlesStormPylonProj>();

        if (player.altFunctionUse == 2)
        {
            st.AltCooldown = 14;
            List<Projectile> pylons = CanticlesHelpers.CollectOwnedSorted(player, pylonType);
            Projectile near = CanticlesHelpers.FindClosestOwned(player, pylonType, Main.MouseWorld, 62f);

            if (near != null && pylons.Count >= 2 && st.PylonOverchargeCooldown <= 0)
            {
                st.PylonOverchargeCooldown = 48;
                int shotId = st.NextShotId();
                for (int i = 0; i < pylons.Count; i++)
                {
                    Projectile a = pylons[i];
                    Projectile b = pylons[(i + 1) % pylons.Count];
                    if (pylons.Count == 2 && i == 1) break;
                    if (a.Center.Distance(b.Center) <= 680f)
                    {
                        CanticlesHelpers.SpawnRay(source, player, a.Center, b.Center, (int)(damage * 1.25f), knockback * 1.1f,
                            style: 2, delayTicks: i * 2, shotId: shotId, mult: 0.85f, cap: 1.85f);
                    }
                    a.ai[1] = 18f;
                    a.netUpdate = true;
                }

                // Consume oldest pylon in a thunderclap
                Vector2 clap = pylons[0].Center;
                pylons[0].Kill();
                CanticlesHelpers.SpawnBurst(source, player, clap, (int)(damage * 1.35f), knockback * 1.5f,
                    style: 8, radius: 92f, delayTicks: 3, shotId: shotId, mult: 0.90f, cap: 1.85f);

                BattleEffects.Play("Overload", clap, 0.68f, 0.14f, 3);
                BattleEffects.Kick(clap, 2.8f);
                return false;
            }

            if (!CanticlesHelpers.TryResolveOpenSpot(player, Main.MouseWorld, 30f, 520f, out Vector2 spot))
                return false;

            CanticlesHelpers.EnforceCap(player, pylonType, 2); // leave room for 3rd
            Projectile.NewProjectile(source, spot, Vector2.Zero, pylonType, 0, 0f, player.whoAmI, st.NextSerial(), 12f);
            BattleEffects.Play("Lock", spot, 0.56f, 0.18f, 2);
            BattleEffects.Burst(spot, CanticlesArt.StormBlue, 10, 4.2f);
            return false;
        }

        // Primary: Hitscan Fulmination Arc that conducts across deployed Storm Pylons!
        Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = CanticlesHelpers.SafeMuzzle(player, aim, 36f);
        Vector2 end = Targeting.End(muzzle, aim, 540f);
        int beamShotId = st.NextShotId();

        List<Projectile> activePylons = CanticlesHelpers.CollectOwnedSorted(player, pylonType);
        Projectile hitPylon = null;
        float bestScore = float.MaxValue;
        for (int i = 0; i < activePylons.Count; i++)
        {
            Projectile p = activePylons[i];
            float dRay = CanticlesHelpers.DistancePointToSegment(p.Center, muzzle, end);
            float dMouse = p.Center.Distance(Main.MouseWorld);
            if (dRay <= 42f || dMouse <= 50f)
            {
                float score = MathF.Min(dRay, dMouse);
                if (score < bestScore && Collision.CanHitLine(muzzle, 2, 2, p.Center, 2, 2))
                {
                    bestScore = score;
                    hitPylon = p;
                }
            }
        }

        if (hitPylon == null)
        {
            CanticlesHelpers.SpawnRay(source, player, muzzle, end, damage, knockback,
                style: 1, delayTicks: 0, shotId: beamShotId, mult: 1.0f, cap: 1.0f);
            BattleEffects.Play("Gauss", muzzle, 0.54f, 0.12f, 3);
            BattleEffects.Kick(muzzle, 1.5f);
            return false;
        }

        // Conduct: Muzzle -> hitPylon -> remaining pylons -> best target near final pylon!
        CanticlesHelpers.SpawnRay(source, player, muzzle, hitPylon.Center, (int)(damage * 0.72f), knockback * 0.8f,
            style: 1, delayTicks: 0, shotId: beamShotId, mult: 0.65f, cap: 1.75f);
        hitPylon.ai[1] = 16f;
        hitPylon.netUpdate = true;

        Vector2 current = hitPylon.Center;
        int step = 1;
        for (int i = 0; i < activePylons.Count; i++)
        {
            Projectile next = activePylons[i];
            if (next.whoAmI == hitPylon.whoAmI) continue;
            if (current.Distance(next.Center) > 640f) continue;

            CanticlesHelpers.SpawnRay(source, player, current, next.Center, (int)(damage * 0.90f), knockback,
                style: 2, delayTicks: step * 2, shotId: beamShotId, mult: 0.72f, cap: 1.75f);
            next.ai[1] = 16f;
            next.netUpdate = true;
            current = next.Center;
            step++;
        }

        // Terminal discharge from final pylon into nearest hostile
        int enemy = CanticlesHelpers.FindBestEnemy(current, 460f, requireLoS: true);
        Vector2 termEnd = enemy >= 0
            ? Main.npc[enemy].Center
            : Targeting.End(current, (Main.MouseWorld - current).SafeNormalize(aim), 360f);

        CanticlesHelpers.SpawnRay(source, player, current, termEnd, (int)(damage * 1.15f), knockback * 1.1f,
            style: 2, delayTicks: step * 2, shotId: beamShotId, mult: 0.95f, cap: 1.75f);

        BattleEffects.Play("Split", muzzle, 0.60f, 0.22f, 3);
        BattleEffects.Kick(muzzle, 2.0f);
        return false;
    }

    protected override string LiveStatusText(Player player, CanticlesPlayer st)
    {
        int count = CanticlesHelpers.CountOwned(player, ModContent.ProjectileType<CanticlesStormPylonProj>());
        return Words.Text("Ascension.Canticles.Status66", count, 3);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(10)
            .AddIngredient<Resonator>(2)
            .AddIngredient(ItemID.SoulofMight, 8)
            .AddIngredient(ItemID.Wire, 20)
            .AddTile<ImperialForge>()
            .Register();
    }
}

/// <summary>
/// SealWeapon67 — Aether-Loom Spindle (Post-Mech Spatial-Weaving Weapon).
/// LMB: Fires a Shuttle Needle that embeds an Astral Pin on impact (max 4, FIFO). Consecutive Pins weave taut
///      Astral Weft Threads that slice enemies crossing them!
/// RMB: Severs all woven Weft Threads in a razor Loom-Shear Volley along every thread line AND zips the player
///      along the silk to their newest Pin if within 540px and safe!
/// </summary>
public sealed class SealWeapon67 : CanticlesWeapon
{
    public override int WeaponIndex => 67;
    public override Color AccentColor(CanticlesPlayer st) => CanticlesArt.LoomCyan;

    public override void SetDefaults() =>
        InitPsyker(78, 12, 19, 3.8f, 20, ItemRarityID.Pink, 6, 80, ModContent.ProjectileType<CanticlesShuttleProj>(), 18f);

    public override bool AltFunctionUse(Player player) =>
        CanticlesHelpers.CountOwned(player, ModContent.ProjectileType<CanticlesAstralPinProj>()) > 0
        && player.GetModPlayer<CanticlesPlayer>().AltCooldown <= 0;

    public override float UseTimeMultiplier(Player player) => player.altFunctionUse == 2 ? 0.65f : 1f;
    public override float UseAnimationMultiplier(Player player) => player.altFunctionUse == 2 ? 0.65f : 1f;

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2)
            mult *= 1.25f;
    }

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && !AltFunctionUse(player))
            return false;
        return base.CanUseItem(player);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var st = player.GetModPlayer<CanticlesPlayer>();
        st.CastFlashTicks = 6;

        if (player.altFunctionUse == 2)
        {
            List<Projectile> pins = CanticlesHelpers.CollectOwnedSorted(player, ModContent.ProjectileType<CanticlesAstralPinProj>());
            if (pins.Count == 0) return false;

            st.AltCooldown = 20;
            int shotId = st.NextShotId();
            Vector2 newestPos = pins[^1].Center;

            // Shear every woven thread between consecutive Pins
            for (int i = 0; i < pins.Count - 1; i++)
            {
                Vector2 a = pins[i].Center;
                Vector2 b = pins[i + 1].Center;
                if (a.Distance(b) <= 680f)
                {
                    CanticlesHelpers.SpawnRay(source, player, a, b, (int)(damage * 1.22f), knockback * 1.1f,
                        style: 3, delayTicks: i * 2, shotId: shotId, mult: 0.85f, cap: 1.85f);
                }
            }

            // Burst at each Pin and release them
            for (int i = 0; i < pins.Count; i++)
            {
                Vector2 pt = pins[i].Center;
                pins[i].Kill();
                CanticlesHelpers.SpawnBurst(source, player, pt, (int)(damage * 0.82f), knockback * 0.8f,
                    style: 9, radius: 66f, delayTicks: 2 + i * 2, shotId: shotId, mult: 0.55f, cap: 1.85f);
            }

            // Active Silk-Zip repositioning to newest Pin if within 540px & off zip cooldown
            if (st.LoomZipCooldown <= 0 && player.Distance(newestPos) is >= 56f and <= 540f)
            {
                Vector2 depart = player.Center;
                Vector2 exitDir = (newestPos - depart).SafeNormalize(Vector2.UnitX * player.direction);
                if (CanticlesHelpers.SafeTeleportPlayer(player, newestPos, immuneTicks: 14, exitVelocity: exitDir * 5.5f + new Vector2(0f, -2.5f)))
                {
                    st.LoomZipCooldown = 42;
                    CanticlesHelpers.SpawnRay(source, player, depart, player.Center, (int)(damage * 0.70f), knockback * 0.6f,
                        style: 3, delayTicks: 0, shotId: shotId, mult: 0.50f, cap: 1.85f);
                    BattleEffects.Play("Blink", player.Center, 0.66f, 0.25f, 3);
                }
            }

            BattleEffects.Play("Cleave", newestPos, 0.64f, 0.16f, 3);
            BattleEffects.Kick(player.Center, 2.2f);
            return false;
        }

        Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = CanticlesHelpers.SafeMuzzle(player, aim, 30f);
        Projectile.NewProjectile(source, muzzle, aim * 18f, type, damage, knockback, player.whoAmI);
        BattleEffects.Play("Las", muzzle, 0.48f, 0.28f, 3);
        return false;
    }

    protected override string LiveStatusText(Player player, CanticlesPlayer st)
    {
        int pins = CanticlesHelpers.CountOwned(player, ModContent.ProjectileType<CanticlesAstralPinProj>());
        return Words.Text("Ascension.Canticles.Status67", pins, 4);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<RunePlate>(2)
            .AddIngredient<HiveSynapse>(2)
            .AddIngredient(ItemID.HallowedBar, 8)
            .AddIngredient(ItemID.SoulofFright, 6)
            .AddTile<ImperialForge>()
            .Register();
    }
}

/// <summary>
/// SealWeapon68 — Sanguine Canticle Athame (Post-Plantera Sanguine Psy-Blade).
/// LMB: Carves a piercing Sanguine Psi-Crescent (Frenzy = fast tight arc, Reaper = wide high-pen arc)
///      building up to 4 orbiting Verse Sigils on real hits.
/// RMB: With Verses orbiting, performs an active Sanguine Lunge-Step toward cursor while firing ALL Verses
///      as converging Guillotine Rays (4 Verses crowns the convergence with a Crimson Rose-Seal Rupture!).
///      With 0 Verses, tunes Stance (Frenzy <-> Reaper) for 0 mana.
/// </summary>
public sealed class SealWeapon68 : CanticlesWeapon
{
    public override int WeaponIndex => 68;
    public override Color AccentColor(CanticlesPlayer st) => st.SanguineStance == 0 ? CanticlesArt.SangRed : CanticlesArt.SangGold;

    public override void SetDefaults() =>
        InitPsyker(96, 14, 18, 5.2f, 24, ItemRarityID.Lime, 8, 50, ModContent.ProjectileType<CanticlesCrescentProj>(), 15.5f);

    public override bool AltFunctionUse(Player player) => player.GetModPlayer<CanticlesPlayer>().AltCooldown <= 0;

    public override float UseTimeMultiplier(Player player)
    {
        if (player.altFunctionUse == 2) return 0.72f;
        return player.GetModPlayer<CanticlesPlayer>().SanguineStance == 0 ? 0.80f : 1.15f;
    }

    public override float UseAnimationMultiplier(Player player) => UseTimeMultiplier(player);

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2)
            mult = player.GetModPlayer<CanticlesPlayer>().SanguineVerses > 0 ? mult * 1.15f : 0f;
    }

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && player.GetModPlayer<CanticlesPlayer>().AltCooldown > 0)
            return false;
        return base.CanUseItem(player);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var st = player.GetModPlayer<CanticlesPlayer>();
        st.CastFlashTicks = 7;

        if (player.altFunctionUse == 2)
        {
            if (st.SanguineVerses <= 0)
            {
                st.AltCooldown = 14;
                st.SanguineStance = 1 - st.SanguineStance;
                BattleEffects.Play("Lock", player.Center, 0.54f, st.SanguineStance == 0 ? 0.18f : -0.14f, 2);
                BattleEffects.Burst(player.MountedCenter, AccentColor(st), 8, 3.4f);
                return false;
            }

            st.AltCooldown = 30;
            int verses = st.SanguineVerses;
            st.SanguineVerses = 0;
            st.SanguineVerseDecay = 0;

            Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
            Vector2 focal = player.Center + aim * MathF.Min(360f, MathF.Max(120f, player.Distance(Main.MouseWorld)));

            // Active Sanguine Lunge-Step toward aim
            CanticlesHelpers.ApplyVaultImpulse(player, aim * 12.2f + new Vector2(0f, -2.2f), immuneTicks: 12);

            int shotId = st.NextShotId();
            for (int i = 0; i < verses; i++)
            {
                float ang = i * (MathHelper.TwoPi / verses) + aim.ToRotation();
                Vector2 origin = player.MountedCenter + ang.ToRotationVector2() * 38f;
                Vector2 rayDir = (focal - origin).SafeNormalize(aim);
                Vector2 rayEnd = Targeting.End(origin, rayDir, 440f);
                CanticlesHelpers.SpawnRay(source, player, origin, rayEnd, (int)(damage * 0.92f), knockback * 0.9f,
                    style: 4, delayTicks: i * 2, shotId: shotId, mult: 0.65f, cap: 2.05f);
            }

            if (verses >= 4)
            {
                CanticlesHelpers.SpawnBurst(source, player, focal, (int)(damage * 1.65f), knockback * 1.6f,
                    style: 10, radius: 106f, delayTicks: 6, shotId: shotId, mult: 1.05f, cap: 2.05f);
                BattleEffects.Play("Rift", focal, 0.72f, 0.05f, 3);
            }

            BattleEffects.Play("Cleave", player.Center, 0.68f, 0.10f, 3);
            BattleEffects.Kick(player.Center, 2.8f);
            return false;
        }

        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = CanticlesHelpers.SafeMuzzle(player, dir, 30f);
        bool reaper = st.SanguineStance == 1;
        Projectile.NewProjectile(source, muzzle, dir * (reaper ? 14.5f : 17f), type,
            reaper ? (int)(damage * 1.18f) : (int)(damage * 0.92f),
            reaper ? knockback * 1.25f : knockback * 0.85f,
            player.whoAmI, reaper ? 1f : 0f);

        BattleEffects.Play("Cleave", muzzle, 0.50f, reaper ? -0.14f : 0.16f, 3);
        return false;
    }

    protected override string LiveStatusText(Player player, CanticlesPlayer st)
    {
        string stance = Words.Text(st.SanguineStance == 0 ? "Ascension.Canticles.ModeFrenzy" : "Ascension.Canticles.ModeReaper");
        return Words.Text("Ascension.Canticles.Status68", stance, st.SanguineVerses, 4);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<BloodEmber>(1)
            .AddIngredient<RotHeart>(1)
            .AddIngredient(ItemID.Ectoplasm, 10)
            .AddIngredient<WarpEssence>(10)
            .AddTile<ImperialForge>()
            .Register();
    }
}

/// <summary>
/// SealWeapon69 — Empyrean Choir-Reliquary (Endgame Boss-Spoil Psyker Pinnacle).
/// LMB: Channels the active Choir Movement (Radiance Lance / Tempest Twin-Spiral / Requiem Psalm Orb) —
///      firing through an active Choir-Halo amplifies & transforms each Movement!
/// RMB: Deploys/repositions a grand Empyrean Choir-Halo (max 2, FIFO) AND cycles to the next Movement.
///      Tapping RMB on an existing Halo (or holding Down with Halos active) collapses all Halos into
///      Empyrean Crescendo Judgement + grants CanticlesChoirBuff!
/// </summary>
public sealed class SealWeapon69 : CanticlesWeapon
{
    public override int WeaponIndex => 69;

    public override Color AccentColor(CanticlesPlayer st) => st.EmpyreanMovement switch
    {
        1 => CanticlesArt.EmpCyan,
        2 => CanticlesArt.EmpCrimson,
        _ => CanticlesArt.EmpGold
    };

    public override void SetDefaults() =>
        InitPsyker(122, 15, 20, 5.5f, 30, ItemRarityID.Yellow, 11, 50, ModContent.ProjectileType<CanticlesEmpyreanShotProj>(), 16f);

    public override bool AltFunctionUse(Player player) => CanCastAlt(player);

    public override float UseTimeMultiplier(Player player) => player.altFunctionUse == 2 ? 0.68f : 1f;
    public override float UseAnimationMultiplier(Player player) => player.altFunctionUse == 2 ? 0.68f : 1f;

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2)
            mult *= 1.20f;
    }

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2 && !CanCastAlt(player))
            return false;
        return base.CanUseItem(player);
    }

    private static bool CanCastAlt(Player player)
    {
        var st = player.GetModPlayer<CanticlesPlayer>();
        if (st.AltCooldown > 0) return false;
        if (player.whoAmI != Main.myPlayer) return true;

        int haloType = ModContent.ProjectileType<CanticlesChoirHaloProj>();
        if (player.controlDown && CanticlesHelpers.CountOwned(player, haloType) > 0)
            return true;
        if (CanticlesHelpers.FindClosestOwned(player, haloType, Main.MouseWorld, 68f) != null)
            return true;

        return CanticlesHelpers.TryResolveOpenSpot(player, Main.MouseWorld, 30f, 560f, out _);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var st = player.GetModPlayer<CanticlesPlayer>();
        st.CastFlashTicks = 8;
        int haloType = ModContent.ProjectileType<CanticlesChoirHaloProj>();

        if (player.altFunctionUse == 2)
        {
            st.AltCooldown = 20;
            List<Projectile> halos = CanticlesHelpers.CollectOwnedSorted(player, haloType);
            Projectile nearHalo = CanticlesHelpers.FindClosestOwned(player, haloType, Main.MouseWorld, 68f);

            // Empyrean Crescendo Collapse!
            if (halos.Count > 0 && (nearHalo != null || player.controlDown))
            {
                int shotId = st.NextShotId();
                for (int i = 0; i < halos.Count; i++)
                {
                    Vector2 pt = halos[i].Center;
                    halos[i].Kill();
                    CanticlesHelpers.SpawnBurst(source, player, pt, (int)(damage * 1.55f), knockback * 1.6f,
                        style: 11, radius: 116f, delayTicks: i * 4, shotId: shotId, mult: 1.05f, cap: 2.0f);
                }

                player.AddBuff(ModContent.BuffType<CanticlesChoirBuff>(), 240);
                BattleEffects.Play("Toll", player.Center, 0.75f, 0.14f, 3);
                BattleEffects.Kick(player.Center, 3.2f);
                return false;
            }

            if (!CanticlesHelpers.TryResolveOpenSpot(player, Main.MouseWorld, 30f, 560f, out Vector2 spot))
                return false;

            // Advance Movement & anchor Choir-Halo matching the new Movement!
            st.EmpyreanMovement = (st.EmpyreanMovement + 1) % 3;
            CanticlesHelpers.EnforceCap(player, haloType, 1); // keep max 2
            Projectile.NewProjectile(source, spot, Vector2.Zero, haloType, 0, 0f, player.whoAmI,
                st.NextSerial(), st.EmpyreanMovement, 14f);

            BattleEffects.Play("Ready", spot, 0.62f, st.EmpyreanMovement * 0.12f, 2);
            BattleEffects.Burst(spot, AccentColor(st), 12, 4.6f);
            return false;
        }

        Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = CanticlesHelpers.SafeMuzzle(player, aim, 36f);
        int move = st.EmpyreanMovement;

        if (move == 0)
        {
            // Movement I — Radiance: Instant piercing Empyrean Lance-Ray; splits into 3 fan-beams if intersecting a Choir-Halo!
            Vector2 end = Targeting.End(muzzle, aim, 640f);
            int shotId = st.NextShotId();
            Projectile halo = FindHaloOnRay(player, muzzle, end);

            if (halo == null)
            {
                CanticlesHelpers.SpawnRay(source, player, muzzle, end, (int)(damage * 1.08f), knockback,
                    style: 5, delayTicks: 0, shotId: shotId, mult: 1.0f, cap: 1.0f);
            }
            else
            {
                CanticlesHelpers.SpawnRay(source, player, muzzle, halo.Center, (int)(damage * 0.72f), knockback * 0.8f,
                    style: 5, delayTicks: 0, shotId: shotId, mult: 0.68f, cap: 1.85f);
                halo.ai[2] = 18f;
                halo.netUpdate = true;

                Vector2 baseDir = (Main.MouseWorld - halo.Center).SafeNormalize(aim);
                for (int i = -1; i <= 1; i++)
                {
                    Vector2 fanDir = baseDir.RotatedBy(i * 0.22f);
                    Vector2 fanEnd = Targeting.End(halo.Center, fanDir, 600f);
                    CanticlesHelpers.SpawnRay(source, player, halo.Center, fanEnd, (int)(damage * 0.92f), knockback,
                        style: 5, delayTicks: 2 + Math.Abs(i), shotId: shotId, mult: 0.78f, cap: 1.85f);
                }
            }

            BattleEffects.Play("Las", muzzle, 0.62f, 0.08f, 3);
            BattleEffects.Kick(muzzle, 2.0f);
            return false;
        }
        else if (move == 1)
        {
            // Movement II — Tempest: Twin curving astral bolts that amplify if passing through a Choir-Halo
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 dir = aim.RotatedBy(s * 0.24f);
                Projectile.NewProjectile(source, muzzle, dir * 15f, type, (int)(damage * 0.64f),
                    knockback * 0.7f, player.whoAmI, 1f, s);
            }
            BattleEffects.Play("Split", muzzle, 0.56f, 0.20f, 3);
            return false;
        }
        else
        {
            // Movement III — Requiem: Slow-gliding Gravity Psalm Orb that expands into Judgement Pillar via Choir-Halo
            Projectile.NewProjectile(source, muzzle, aim * 9.5f, type, (int)(damage * 1.05f),
                knockback * 1.2f, player.whoAmI, 2f, 0f);
            BattleEffects.Play("Warp", muzzle, 0.58f, -0.14f, 3);
            return false;
        }
    }

    private static Projectile FindHaloOnRay(Player player, Vector2 start, Vector2 end)
    {
        int haloType = ModContent.ProjectileType<CanticlesChoirHaloProj>();
        Projectile best = null;
        float bestDist = float.MaxValue;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != player.whoAmI || p.type != haloType) continue;
            float dRay = CanticlesHelpers.DistancePointToSegment(p.Center, start, end);
            if (dRay <= 48f && start.Distance(p.Center) < bestDist)
            {
                bestDist = start.Distance(p.Center);
                best = p;
            }
        }
        return best;
    }

    protected override string LiveStatusText(Player player, CanticlesPlayer st)
    {
        int halos = CanticlesHelpers.CountOwned(player, ModContent.ProjectileType<CanticlesChoirHaloProj>());
        string mv = Words.Text(st.EmpyreanMovement switch
        {
            1 => "Ascension.Canticles.MoveTempest",
            2 => "Ascension.Canticles.MoveRequiem",
            _ => "Ascension.Canticles.MoveRadiance"
        });
        return Words.Text("Ascension.Canticles.Status69", mv, halos, 2);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<PrismEye>(1)
            .AddIngredient<DiscordPearl>(1)
            .AddIngredient<CrownShard>(1)
            .AddIngredient<TyrantFang>(1)
            .AddIngredient<RunePlate>(2)
            .AddIngredient(ItemID.Ectoplasm, 12)
            .AddTile<ImperialForge>()
            .Register();
    }
}
