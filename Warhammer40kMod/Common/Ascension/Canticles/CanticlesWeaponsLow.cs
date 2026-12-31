using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;
using Warhammer40kMod.Content.Items.Materials;
using Warhammer40kMod.Content.Tiles;

namespace Warhammer40kMod.Common.Ascension;

// =============================================================================
// SealWeapon58..63 — Entry Pre-Hardmode through Early Hardmode Psyker Weapons
// =============================================================================

/// <summary>
/// SealWeapon58 — Astrolabe of Omen (Entry Pre-Boss Divination Weapon).
/// LMB: Fires Omen Darts (Narrow piercing lance OR Tri-Arc converging fan) that plant lingering Omen Marks (max 3).
/// RMB: With Marks active, collapses all Marks in starlight cross-cuts & grants 3 Prescience flanking shots.
///      With 0 Marks, tunes Astrolabe Bearing (Narrow <-> Tri-Arc) for 0 mana.
/// </summary>
public sealed class SealWeapon58 : CanticlesWeapon
{
    public override int WeaponIndex => 58;
    public override Color AccentColor(CanticlesPlayer st) => st.AstrolabeMode == 0 ? CanticlesArt.OmenMid : CanticlesArt.OmenGold;

    public override void SetDefaults() =>
        InitPsyker(21, 7, 20, 2.8f, 4, ItemRarityID.Blue, 0, 85, ModContent.ProjectileType<CanticlesDartProj>(), 15f);

    public override bool AltFunctionUse(Player player) => player.GetModPlayer<CanticlesPlayer>().AltCooldown <= 0;

    public override float UseTimeMultiplier(Player player) => player.altFunctionUse == 2 ? 0.65f : 1f;
    public override float UseAnimationMultiplier(Player player) => player.altFunctionUse == 2 ? 0.65f : 1f;

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2)
        {
            int marks = CanticlesHelpers.CountOwned(player, ModContent.ProjectileType<CanticlesOmenMarkProj>());
            mult = marks > 0 ? mult * 1.4f : 0f;
        }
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
        st.CastFlashTicks = 6;

        if (player.altFunctionUse == 2)
        {
            st.AltCooldown = 16;
            List<Projectile> marks = CanticlesHelpers.CollectOwnedSorted(player, ModContent.ProjectileType<CanticlesOmenMarkProj>());
            if (marks.Count == 0)
            {
                st.AstrolabeMode = 1 - st.AstrolabeMode;
                BattleEffects.Play("Lock", player.Center, 0.55f, st.AstrolabeMode == 0 ? 0.15f : -0.10f, 2);
                BattleEffects.Burst(player.MountedCenter, AccentColor(st), 8, 3.2f);
                return false;
            }

            int shotId = st.NextShotId();
            for (int i = 0; i < marks.Count; i++)
            {
                Vector2 pt = marks[i].Center;
                marks[i].Kill();
                CanticlesHelpers.SpawnBurst(source, player, pt, (int)(damage * 1.15f), knockback * 1.1f,
                    style: 0, radius: 66f, delayTicks: i * 3, shotId: shotId, mult: 0.72f, cap: 1.65f);
            }

            st.AstrolabePrescienceShots = 3;
            BattleEffects.Play("Split", player.Center, 0.60f, 0.14f, 3);
            BattleEffects.Kick(player.Center, 1.8f);
            return false;
        }

        Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = CanticlesHelpers.SafeMuzzle(player, aim, 30f);

        if (st.AstrolabeMode == 0)
        {
            // Narrow Lance: fast piercing star needle
            Projectile.NewProjectile(source, muzzle, aim * 17.5f, type, (int)(damage * 1.08f), knockback, player.whoAmI, 0f, 1f);
        }
        else
        {
            // Tri-Arc Fan: 3 converging needles
            for (int i = -1; i <= 1; i++)
            {
                Vector2 dir = aim.RotatedBy(i * 0.17f);
                Projectile.NewProjectile(source, muzzle, dir * 13.5f, type, Math.Max(1, (int)(damage * 0.54f)),
                    knockback * 0.7f, player.whoAmI, 1f, i == 0 ? 1f : 0f);
            }
        }

        if (st.AstrolabePrescienceShots > 0)
        {
            st.AstrolabePrescienceShots--;
            Vector2 perp = new(-aim.Y, aim.X);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 flankStart = muzzle + perp * (s * 18f);
                Vector2 flankVel = (aim * 15f + perp * (s * 3.5f));
                Projectile.NewProjectile(source, flankStart, flankVel, type, Math.Max(1, (int)(damage * 0.48f)),
                    knockback * 0.5f, player.whoAmI, 2f, 0f);
            }
        }

        BattleEffects.Play("Las", muzzle, 0.45f, st.AstrolabeMode == 0 ? 0.25f : 0.05f, 3);
        return false;
    }

    protected override string LiveStatusText(Player player, CanticlesPlayer st)
    {
        int marks = CanticlesHelpers.CountOwned(player, ModContent.ProjectileType<CanticlesOmenMarkProj>());
        string mode = Words.Text(st.AstrolabeMode == 0 ? "Ascension.Canticles.ModeNarrow" : "Ascension.Canticles.ModeTriArc");
        return Words.Text("Ascension.Canticles.Status58", mode, marks, st.AstrolabePrescienceShots);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddRecipeGroup(RecipeGroupID.IronBar, 6)
            .AddIngredient(ItemID.FallenStar, 4)
            .AddIngredient(ItemID.Glass, 8)
            .AddTile(TileID.Anvils)
            .Register();
    }
}

/// <summary>
/// SealWeapon59 — Ember-Censer of Ignis (Early Pre-Hardmode Pyromancy).
/// LMB: Lobs a Cinder Glob that ignites a lingering Ashen Brazier sigil (max 3).
/// RMB: Detonates all active Braziers in an escalating Backdraft Pyre + grants an active Thermal Updraft Vault
///      when standing near a detonated Brazier (never wastes mana if 0 Braziers exist).
/// </summary>
public sealed class SealWeapon59 : CanticlesWeapon
{
    public override int WeaponIndex => 59;
    public override Color AccentColor(CanticlesPlayer st) => CanticlesArt.IgnisMid;

    public override void SetDefaults() =>
        InitPsyker(25, 9, 24, 3.8f, 6, ItemRarityID.Green, 1, 40, ModContent.ProjectileType<CanticlesCinderProj>(), 11.5f);

    public override bool AltFunctionUse(Player player) =>
        CanticlesHelpers.CountOwned(player, ModContent.ProjectileType<CanticlesBrazierProj>()) > 0
        && player.GetModPlayer<CanticlesPlayer>().AltCooldown <= 0;

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2)
            mult *= 1.33f;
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
        st.CastFlashTicks = 7;

        if (player.altFunctionUse == 2)
        {
            List<Projectile> braziers = CanticlesHelpers.CollectOwnedSorted(player, ModContent.ProjectileType<CanticlesBrazierProj>());
            if (braziers.Count == 0) return false;

            st.AltCooldown = 18;
            int shotId = st.NextShotId();
            bool nearAny = false;
            Vector2 nearestPos = player.Center;
            float bestDistSq = 195f * 195f;

            for (int i = 0; i < braziers.Count; i++)
            {
                Vector2 pt = braziers[i].Center;
                float dSq = player.Center.DistanceSQ(pt);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    nearestPos = pt;
                    nearAny = true;
                }

                braziers[i].Kill();
                float scale = 1.25f + i * 0.22f;
                CanticlesHelpers.SpawnBurst(source, player, pt, (int)(damage * scale), knockback * 1.4f,
                    style: 1, radius: 78f + i * 14f, delayTicks: i * 4, shotId: shotId, mult: 0.78f, cap: 1.85f);
            }

            if (nearAny && st.ThermalVaultCooldown <= 0)
            {
                st.ThermalVaultCooldown = 40;
                Vector2 away = (player.Center - nearestPos).SafeNormalize(-Vector2.UnitY);
                Vector2 vault = new(away.X * 6.5f, MathF.Min(-10.5f, away.Y * 10.5f - 4.5f));
                CanticlesHelpers.ApplyVaultImpulse(player, vault, immuneTicks: 10);
                BattleEffects.Play("Boost", player.Center, 0.62f, 0.10f, 2);
            }

            BattleEffects.Play("Melta", player.Center, 0.65f, 0.06f, 3);
            BattleEffects.Kick(player.Center, 2.8f);
            return false;
        }

        Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = CanticlesHelpers.SafeMuzzle(player, aim, 26f);
        Projectile.NewProjectile(source, muzzle, aim * 11.5f + new Vector2(0f, -2.0f), type, damage, knockback, player.whoAmI);
        BattleEffects.Play("Warp", muzzle, 0.48f, -0.12f, 3);
        return false;
    }

    protected override string LiveStatusText(Player player, CanticlesPlayer st)
    {
        int count = CanticlesHelpers.CountOwned(player, ModContent.ProjectileType<CanticlesBrazierProj>());
        return Words.Text("Ascension.Canticles.Status59", count, 3);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(4)
            .AddIngredient(ItemID.Torch, 12)
            .AddIngredient(ItemID.FallenStar, 4)
            .AddTile<ImperialForge>()
            .Register();
    }
}

/// <summary>
/// SealWeapon60 — Grav-Fork of Telekinesis (Post-Evil Pre-Hardmode Telekinesis).
/// LMB: Fires a Kinetic Concussion Wave matching polarity — Repulse (heavy knockback + wall-shatter) or Vortex (pull-snare).
/// RMB: Flips polarity (Repulse <-> Vortex) while performing a directional Telekinetic Vault!
/// </summary>
public sealed class SealWeapon60 : CanticlesWeapon
{
    public override int WeaponIndex => 60;
    public override Color AccentColor(CanticlesPlayer st) => st.GravPolarity == 0 ? CanticlesArt.GravCyan : CanticlesArt.GravAmber;

    public override void SetDefaults() =>
        InitPsyker(33, 10, 22, 6.2f, 8, ItemRarityID.Orange, 2, 20, ModContent.ProjectileType<CanticlesWaveProj>(), 14f);

    public override bool AltFunctionUse(Player player) => player.GetModPlayer<CanticlesPlayer>().AltCooldown <= 0;

    public override float UseTimeMultiplier(Player player) => player.altFunctionUse == 2 ? 0.72f : 1f;
    public override float UseAnimationMultiplier(Player player) => player.altFunctionUse == 2 ? 0.72f : 1f;

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2)
            mult *= 0.80f;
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
        Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = CanticlesHelpers.SafeMuzzle(player, aim, 30f);

        if (player.altFunctionUse == 2)
        {
            st.AltCooldown = 28;
            bool wasRepulse = st.GravPolarity == 0;
            st.GravPolarity = 1 - st.GravPolarity;

            // Fire a kinetic shock burst along aim while vaulting opposite (Repulse) or forward (Vortex)
            Vector2 vaultVel = wasRepulse
                ? (-aim * 10.2f + new Vector2(0f, -3.2f))
                : (aim * 11.0f + new Vector2(0f, -2.5f));
            CanticlesHelpers.ApplyVaultImpulse(player, vaultVel, immuneTicks: 10);

            CanticlesHelpers.SpawnBurst(source, player, muzzle + aim * 24f, (int)(damage * 0.90f),
                wasRepulse ? knockback * 1.5f : knockback * 0.4f,
                style: 2, radius: 74f, delayTicks: 0);

            BattleEffects.Play(wasRepulse ? "Wave" : "Blink", player.Center, 0.62f, wasRepulse ? 0.08f : 0.22f, 3);
            BattleEffects.Kick(player.Center, 2.2f);
            return false;
        }

        Projectile.NewProjectile(source, muzzle, aim * 14f, type, damage,
            st.GravPolarity == 0 ? knockback * 1.35f : knockback * 0.25f,
            player.whoAmI, st.GravPolarity);

        BattleEffects.Play("Sonic", muzzle, 0.52f, st.GravPolarity == 0 ? 0.16f : -0.14f, 3);
        return false;
    }

    protected override string LiveStatusText(Player player, CanticlesPlayer st)
    {
        string pol = Words.Text(st.GravPolarity == 0 ? "Ascension.Canticles.ModeRepulse" : "Ascension.Canticles.ModeVortex");
        return Words.Text("Ascension.Canticles.Status60", pol);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(6)
            .AddRecipeGroup(WarhammerRecipeSystem.EvilBarGroup, 6)
            .AddIngredient(ItemID.FallenStar, 5)
            .AddTile<ImperialForge>()
            .Register();
    }
}

/// <summary>
/// SealWeapon61 — Vena-Chalice of Biomancy (Post-Evil / Jungle Biomancy).
/// LMB: Launches a Sanguine Leech-Ribbon that pierces foes and builds Vitality Charges (max 6) on real combat targets.
/// RMB: Deploys/relocates a hovering Vitality Bio-Font at cursor; or if cursor is near an active Font with >=2 charges,
///      overflows the Font into a Bio-Rupture Shockwave + capped balanced vitality restoration!
/// </summary>
public sealed class SealWeapon61 : CanticlesWeapon
{
    public override int WeaponIndex => 61;
    public override Color AccentColor(CanticlesPlayer st) => st.BioCharges >= 4 ? CanticlesArt.BioCore : CanticlesArt.BioGreen;

    public override void SetDefaults() =>
        InitPsyker(35, 11, 23, 3.2f, 8, ItemRarityID.Orange, 2, 50, ModContent.ProjectileType<CanticlesLeechProj>(), 12.5f);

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
        if (st.AltCooldown > 0) return false;
        if (player.whoAmI != Main.myPlayer) return true;

        Projectile font = CanticlesHelpers.FindClosestOwned(player, ModContent.ProjectileType<CanticlesBioFontProj>(), Main.MouseWorld, 92f);
        if (font != null && st.BioCharges >= 2)
            return true;

        return CanticlesHelpers.TryResolveOpenSpot(player, Main.MouseWorld, 28f, 440f, out _);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var st = player.GetModPlayer<CanticlesPlayer>();
        st.CastFlashTicks = 7;

        if (player.altFunctionUse == 2)
        {
            st.AltCooldown = 20;
            int fontType = ModContent.ProjectileType<CanticlesBioFontProj>();
            Projectile nearFont = CanticlesHelpers.FindClosestOwned(player, fontType, Main.MouseWorld, 92f);

            // Overflow harvest if aiming at existing Bio-Font with >=2 charges
            if (nearFont != null && st.BioCharges >= 2)
            {
                int charges = st.BioCharges;
                st.BioCharges = 0;
                Vector2 pt = nearFont.Center;
                nearFont.ai[1] = 18f;
                nearFont.netUpdate = true;

                float mult = 1.0f + charges * 0.24f;
                CanticlesHelpers.SpawnBurst(source, player, pt, (int)(damage * mult), knockback * 1.4f,
                    style: 3, radius: 74f + charges * 10f);

                if (st.BioSiphonCooldown <= 0 && player.Distance(pt) <= 360f)
                {
                    int heal = Math.Min(28, 6 + charges * 4);
                    player.Heal(heal);
                    st.BioSiphonCooldown = 360; // 6-second balance cap on burst healing
                }

                BattleEffects.Play("Wave", pt, 0.65f, 0.12f, 3);
                BattleEffects.Kick(pt, 2.4f);
                return false;
            }

            if (!CanticlesHelpers.TryResolveOpenSpot(player, Main.MouseWorld, 28f, 440f, out Vector2 spot))
                return false;

            CanticlesHelpers.EnforceCap(player, fontType, 0);
            Projectile.NewProjectile(source, spot, Vector2.Zero, fontType, 0, 0f, player.whoAmI, st.NextSerial(), 12f);
            BattleEffects.Play("Blink", spot, 0.56f, -0.06f, 2);
            BattleEffects.Burst(spot, CanticlesArt.BioGreen, 10, 3.8f);
            return false;
        }

        Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = CanticlesHelpers.SafeMuzzle(player, aim, 28f);
        Projectile.NewProjectile(source, muzzle, aim * 12.5f, type, damage, knockback, player.whoAmI);
        BattleEffects.Play("Spit", muzzle, 0.52f, 0.14f, 3);
        return false;
    }

    protected override string LiveStatusText(Player player, CanticlesPlayer st)
    {
        int fonts = CanticlesHelpers.CountOwned(player, ModContent.ProjectileType<CanticlesBioFontProj>());
        return Words.Text("Ascension.Canticles.Status61", st.BioCharges, 6, fonts);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<TyranidChitin>(6)
            .AddIngredient(ItemID.JungleSpores, 8)
            .AddIngredient(ItemID.LifeCrystal, 1)
            .AddTile<ImperialForge>()
            .Register();
    }
}

/// <summary>
/// SealWeapon62 — Choir-Bell of Telepathy (Late Pre-Hardmode Telepathy).
/// LMB: Rings a wall-passing Psychic Chime Wave tuned to Dirge (wide heavy slow/confuse) or Paean (fast multi-pierce),
///      leaving lingering Toll-Echo Rings (max 3).
/// RMB: With Echoes active, strikes Cathedral Knell — detonating all Echoes + arcing telepathic links between pairs!
///      With 0 Echoes, tunes Harmonic (Dirge <-> Paean) for 0 mana.
/// </summary>
public sealed class SealWeapon62 : CanticlesWeapon
{
    public override int WeaponIndex => 62;
    public override Color AccentColor(CanticlesPlayer st) => st.BellHarmonic == 0 ? CanticlesArt.BellBronze : CanticlesArt.BellViolet;

    public override void SetDefaults() =>
        InitPsyker(40, 11, 24, 4.5f, 10, ItemRarityID.Orange, 2, 90, ModContent.ProjectileType<CanticlesChimeProj>(), 11f);

    public override bool AltFunctionUse(Player player) => player.GetModPlayer<CanticlesPlayer>().AltCooldown <= 0;

    public override float UseTimeMultiplier(Player player)
    {
        if (player.altFunctionUse == 2) return 0.70f;
        return player.GetModPlayer<CanticlesPlayer>().BellHarmonic == 1 ? 0.82f : 1.05f;
    }

    public override float UseAnimationMultiplier(Player player) => UseTimeMultiplier(player);

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2)
        {
            int echoes = CanticlesHelpers.CountOwned(player, ModContent.ProjectileType<CanticlesTollEchoProj>());
            mult = echoes > 0 ? mult * 1.20f : 0f;
        }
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
        st.CastFlashTicks = 8;

        if (player.altFunctionUse == 2)
        {
            st.AltCooldown = 18;
            List<Projectile> echoes = CanticlesHelpers.CollectOwnedSorted(player, ModContent.ProjectileType<CanticlesTollEchoProj>());
            if (echoes.Count == 0)
            {
                st.BellHarmonic = 1 - st.BellHarmonic;
                BattleEffects.Play("Toll", player.Center, 0.52f, st.BellHarmonic == 0 ? -0.15f : 0.20f, 2);
                BattleEffects.Burst(player.MountedCenter, AccentColor(st), 8, 3.2f);
                return false;
            }

            int shotId = st.NextShotId();
            Vector2[] pts = new Vector2[echoes.Count];
            for (int i = 0; i < echoes.Count; i++)
            {
                pts[i] = echoes[i].Center;
                echoes[i].Kill();
                CanticlesHelpers.SpawnBurst(source, player, pts[i], (int)(damage * 1.15f), knockback * 1.2f,
                    style: 4, radius: 74f, delayTicks: i * 3, shotId: shotId, mult: 0.72f, cap: 1.75f);
            }

            // Telepathic resonance arcs linking consecutive Echo rings
            for (int i = 0; i < pts.Length - 1; i++)
            {
                if (pts[i].Distance(pts[i + 1]) <= 560f)
                {
                    CanticlesHelpers.SpawnRay(source, player, pts[i], pts[i + 1], (int)(damage * 0.80f), knockback * 0.5f,
                        style: 6, delayTicks: 2 + i * 2, shotId: shotId, mult: 0.52f, cap: 1.75f);
                }
            }

            BattleEffects.Play("Toll", player.Center, 0.72f, 0.04f, 3);
            BattleEffects.Kick(player.Center, 2.5f);
            return false;
        }

        Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = CanticlesHelpers.SafeMuzzle(player, aim, 26f);
        float speed = st.BellHarmonic == 1 ? 13.5f : 9.8f;
        Projectile.NewProjectile(source, muzzle, aim * speed, type,
            st.BellHarmonic == 1 ? (int)(damage * 0.92f) : (int)(damage * 1.08f),
            st.BellHarmonic == 0 ? knockback * 1.35f : knockback * 0.75f,
            player.whoAmI, st.BellHarmonic);

        BattleEffects.Play("Sonic", muzzle, 0.50f, st.BellHarmonic == 0 ? -0.18f : 0.18f, 3);
        return false;
    }

    protected override string LiveStatusText(Player player, CanticlesPlayer st)
    {
        int echoes = CanticlesHelpers.CountOwned(player, ModContent.ProjectileType<CanticlesTollEchoProj>());
        string mode = Words.Text(st.BellHarmonic == 0 ? "Ascension.Canticles.ModeDirge" : "Ascension.Canticles.ModePaean");
        return Words.Text("Ascension.Canticles.Status62", mode, echoes, 3);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient<CeramiteBar>(6)
            .AddIngredient(ItemID.Bone, 18)
            .AddIngredient(ItemID.HellstoneBar, 6)
            .AddTile<ImperialForge>()
            .Register();
    }
}

/// <summary>
/// SealWeapon63 — Hex-Grimoire of the Rift (Early Hardmode Combinatorial Malefic Tome).
/// LMB: Fires a Hex-Page Bolt of the active Rune Seal (Fang / Chain / Crown) and leaves a hovering Rune-Page (max 3).
/// RMB: With Pages active, slams the Grimoire shut — flying all Pages to the cursor to collide into a combined
///      Hexagram Detonation scaled by distinct rune variety (capped at 1.95x). With 0 Pages, toggles Auto-Cycle <-> Lock (0 mana).
/// </summary>
public sealed class SealWeapon63 : CanticlesWeapon
{
    public override int WeaponIndex => 63;

    public override Color AccentColor(CanticlesPlayer st) => st.GrimoireRune switch
    {
        1 => CanticlesArt.HexIndigo,
        2 => CanticlesArt.OmenGold,
        _ => CanticlesArt.HexMagenta
    };

    public override void SetDefaults() =>
        InitPsyker(53, 12, 22, 4.0f, 14, ItemRarityID.LightRed, 4, 20, ModContent.ProjectileType<CanticlesHexBoltProj>(), 15f);

    public override bool AltFunctionUse(Player player) => player.GetModPlayer<CanticlesPlayer>().AltCooldown <= 0;

    public override float UseTimeMultiplier(Player player) => player.altFunctionUse == 2 ? 0.68f : 1f;
    public override float UseAnimationMultiplier(Player player) => player.altFunctionUse == 2 ? 0.68f : 1f;

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2)
        {
            int pages = CanticlesHelpers.CountOwned(player, ModContent.ProjectileType<CanticlesHexPageProj>());
            mult = pages > 0 ? mult * 1.20f : 0f;
        }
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
            st.AltCooldown = 18;
            List<Projectile> pages = CanticlesHelpers.CollectOwnedSorted(player, ModContent.ProjectileType<CanticlesHexPageProj>());
            if (pages.Count == 0)
            {
                st.GrimoireLocked = !st.GrimoireLocked;
                if (st.GrimoireLocked)
                    st.GrimoireRune = (st.GrimoireRune + 1) % 3;
                BattleEffects.Play("Lock", player.Center, 0.55f, st.GrimoireLocked ? 0.12f : -0.10f, 2);
                BattleEffects.Burst(player.MountedCenter, AccentColor(st), 8, 3.4f);
                return false;
            }

            // Snap all active Rune-Pages toward cursor to collide & fuse!
            Vector2 target = Main.MouseWorld;
            if (player.Distance(target) > 640f)
                target = player.Center + (target - player.Center).SafeNormalize(Vector2.UnitX * player.direction) * 640f;

            int mask = 0;
            int shotId = st.NextShotId();
            int maxTravel = 6;
            for (int i = 0; i < pages.Count; i++)
            {
                int rune = (int)pages[i].ai[1];
                mask |= 1 << rune;
                float dist = pages[i].Center.Distance(target);
                int travel = Math.Clamp((int)MathF.Ceiling(dist / 18f) + 1, 4, 18);
                if (travel > maxTravel) maxTravel = travel;

                // Command page into collapse flight toward target (ai[2] = 1 triggers guided flight in CanticlesHexPageProj)
                pages[i].ai[2] = 1f;
                pages[i].velocity = (target - pages[i].Center).SafeNormalize(Vector2.UnitX) * 18f;
                pages[i].damage = Math.Max(1, (int)(damage * 0.65f));
                pages[i].timeLeft = travel;
                pages[i].netUpdate = true;
            }

            int distinct = ((mask & 1) != 0 ? 1 : 0) + ((mask & 2) != 0 ? 1 : 0) + ((mask & 4) != 0 ? 1 : 0);
            float comboMult = MathF.Min(1.95f, 0.90f + pages.Count * 0.25f + (distinct - 1) * 0.22f);

            CanticlesHelpers.SpawnBurst(source, player, target, (int)(damage * comboMult), knockback * 1.4f,
                style: 5, radius: 74f + distinct * 16f, delayTicks: Math.Clamp(maxTravel - 1, 4, 16), shotId: shotId, mult: comboMult, cap: 1.95f);

            BattleEffects.Play("Rift", target, 0.64f, 0.08f, 3);
            BattleEffects.Kick(target, 2.6f);
            return false;
        }

        int castRune = st.GrimoireRune;
        if (!st.GrimoireLocked)
            st.GrimoireRune = (st.GrimoireRune + 1) % 3;

        Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = CanticlesHelpers.SafeMuzzle(player, aim, 30f);
        float spd = castRune == 0 ? 17.5f : (castRune == 1 ? 14f : 12.5f);
        Projectile.NewProjectile(source, muzzle, aim * spd, type, damage, knockback, player.whoAmI, castRune);
        BattleEffects.Play("Warp", muzzle, 0.50f, (castRune - 1) * 0.14f, 3);
        return false;
    }

    protected override string LiveStatusText(Player player, CanticlesPlayer st)
    {
        int pages = CanticlesHelpers.CountOwned(player, ModContent.ProjectileType<CanticlesHexPageProj>());
        string rune = Words.Text(st.GrimoireRune switch
        {
            1 => "Ascension.Canticles.RuneChain",
            2 => "Ascension.Canticles.RuneCrown",
            _ => "Ascension.Canticles.RuneFang"
        });
        string lockText = Words.Text(st.GrimoireLocked ? "Ascension.Canticles.Locked" : "Ascension.Canticles.Cycling");
        return Words.Text("Ascension.Canticles.Status63", rune, lockText, pages, 3);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.SpellTome, 1)
            .AddIngredient<WarpEssence>(8)
            .AddIngredient(ItemID.SoulofNight, 8)
            .AddTile<ImperialForge>()
            .Register();
    }
}
