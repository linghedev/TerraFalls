using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;

using Warhammer40kMod.Common.Ascension;

namespace Warhammer40kMod.Content.Trophies;

/// <summary>
/// Chapter C (Brood) signature bio-artillery weapon.
/// Left-click lobs parabolic spore pods that latch onto enemies or surfaces and ripen over 0.6s.
/// Right-click triggers a staggered Synaptic Detonation across all armed pods (blocked if 0 pods exist).
/// </summary>
public sealed class BroodMortar : ModItem
{
    public const int MaxPods = 5;
    public const int RipenTicks = 36;

    public override string Texture => ArmorySprites.WeaponPath(109);

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.damage = 116;
        Item.DamageType = DamageClass.Ranged;
        Item.width = 58;
        Item.height = 36;
        Item.useTime = 26;
        Item.useAnimation = 26;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.knockBack = 7.5f;
        Item.ArmorPenetration = 14;
        Item.value = Item.sellPrice(gold: 8, silver: 50);
        Item.rare = ItemRarityID.Yellow;
        Item.UseSound = null;
        Item.autoReuse = true;
        Item.shoot = ModContent.ProjectileType<BroodPodProj>();
        Item.shootSpeed = 13.5f;
    }

    public override bool AltFunctionUse(Player player) => CountArmablePods(player) > 0;

    public override float UseTimeMultiplier(Player player) =>
        player.altFunctionUse == 2 ? 0.50f : 1f;

    public override float UseAnimationMultiplier(Player player) =>
        player.altFunctionUse == 2 ? 0.50f : 1f;

    public override bool CanUseItem(Player player)
    {
        // Prevent empty right-click animation / input waste when no pods are deployed
        if (player.altFunctionUse == 2)
            return CountArmablePods(player) > 0;

        return base.CanUseItem(player);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var state = player.GetModPlayer<TrophyPlayer>();

        if (player.altFunctionUse == 2)
        {
            List<Projectile> pods = CollectArmablePods(player);
            if (pods.Count == 0)
                return false;

            // Stagger detonations nearest-to-cursor first for readable cascade cadence
            Vector2 cursor = Main.MouseWorld;
            pods.Sort((a, b) => a.Center.DistanceSQ(cursor).CompareTo(b.Center.DistanceSQ(cursor)));
            bool ruptureFinale = pods.Count >= 3;

            for (int i = 0; i < pods.Count; i++)
            {
                Projectile pod = pods[i];
                pod.ai[2] = (ruptureFinale && i == pods.Count - 1) ? 2f : 1f;
                pod.timeLeft = 2 + i * 3;
                pod.netUpdate = true;
            }

            BattleEffects.Play("Chitin", player.Center, 0.56f, 0.22f, 2);
            BattleEffects.Play("Wave", player.Center, 0.48f, -0.08f, 2);
            BattleEffects.Kick(player.Center, 2.0f);
            return false;
        }

        // Enforce active pod cap (5): lobbing a 6th pops the oldest cleanly so shots are never wasted
        List<Projectile> existing = CollectArmablePods(player);
        if (existing.Count >= MaxPods)
        {
            existing.Sort((a, b) => a.localAI[0].CompareTo(b.localAI[0]));
            Projectile oldest = existing[0];
            oldest.timeLeft = 1;
            oldest.netUpdate = true;
        }

        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Vector2 muzzle = player.MountedCenter + dir * 34f - Vector2.UnitY * (3f * player.gravDir);
        if (!Collision.CanHitLine(player.MountedCenter, 2, 2, muzzle, 2, 2))
            muzzle = player.MountedCenter + dir * 10f;

        // Slight upward loft so parabolic mortar arcs feel heavy and tactile
        Vector2 lobVel = velocity + new Vector2(0f, -1.35f * player.gravDir);

        int idx = Projectile.NewProjectile(
            source,
            muzzle,
            lobVel,
            ModContent.ProjectileType<BroodPodProj>(),
            damage,
            knockback,
            player.whoAmI,
            0f,
            0f,
            0f
        );
        if (idx >= 0 && idx < Main.maxProjectiles)
            Main.projectile[idx].localAI[0] = ++state.PodSerial;

        state.RegisterMortarFire(muzzle, dir);
        BattleEffects.Play("Spit", muzzle, 0.62f, -0.22f, 3);
        BattleEffects.Play("Burst", muzzle, 0.36f, -0.35f, 2);
        BattleEffects.Kick(muzzle, 2.6f);
        ArsenalFx.DirectionalSparks(muzzle, dir, DustID.CursedTorch, 6, 4.4f, 0.45f, 1.05f);
        return false;
    }

    internal static int CountActivePods(Player player, out int ripeCount)
    {
        int type = ModContent.ProjectileType<BroodPodProj>();
        int count = 0;
        ripeCount = 0;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != player.whoAmI || p.type != type) continue;
            count++;
            if (p.localAI[1] >= RipenTicks)
                ripeCount++;
        }
        return count;
    }

    private static int CountArmablePods(Player player)
    {
        int type = ModContent.ProjectileType<BroodPodProj>();
        int count = 0;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner == player.whoAmI && p.type == type && p.ai[2] == 0f)
                count++;
        }
        return count;
    }

    private static List<Projectile> CollectArmablePods(Player player)
    {
        int type = ModContent.ProjectileType<BroodPodProj>();
        List<Projectile> list = new();
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner == player.whoAmI && p.type == type && p.ai[2] == 0f)
                list.Add(p);
        }
        return list;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.gameMenu || Main.dedServ || !Main.LocalPlayer.active) return;
        int active = CountActivePods(Main.LocalPlayer, out int ripe);
        tooltips.Add(new TooltipLine(Mod, "BroodPodStatus", Words.Text("Trophies.BroodStatus", active, MaxPods, ripe))
        {
            OverrideColor = ripe > 0 ? TrophyArt.BroodAcidBright : TrophyArt.BroodBone
        });
    }

    public override bool PreDrawInInventory(
        SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor,
        Vector2 origin, float scale)
    {
        Vector2 center = TrophyArt.InventoryCenter(position, frame, origin, scale);
        TrophyArt.DrawBroodMortarIcon(spriteBatch, center, drawColor, 0f, scale);
        return false;
    }

    public override bool PreDrawInWorld(
        SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        TrophyArt.DrawBroodMortarIcon(spriteBatch, Item.Center - Main.screenPosition, lightColor, rotation, scale);
        return false;
    }
}

/// <summary>
/// Parabolic Tyranid spore pod that latches onto enemies or terrain, ripens, and explodes on Synaptic Detonation.
/// ai[0]: 0 = flying, 1 = anchored on surface, 2 = latched onto NPC
/// ai[1]: latched NPC index + 1 (when ai[0] == 2)
/// ai[2]: 0 = normal, 1 = right-click Synaptic Detonation, 2 = right-click Brood Rupture finale
/// localAI[0]: monotonic serial ID on owner; localAI[1]: ripen counter (0..36+)
/// </summary>
public sealed class BroodPodProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Assets/Field/SporeNest";

    private int Phase => (int)Projectile.ai[0];
    private int LatchedNpc => (int)Projectile.ai[1] - 1;
    private int DetonationMode => (int)Projectile.ai[2];
    private bool IsOverripe => Projectile.localAI[1] >= BroodMortar.RipenTicks;

    private bool _latched;
    private bool _remoteTileStopped;
    private bool _detonated;
    private bool _silentDissolve;
    private bool _ripeChimed;

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 600;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool? CanDamage() => Phase == 0 && !_latched ? null : false;

    public override bool? CanHitNPC(NPC target) => Phase == 0 && !_latched ? null : false;

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 0.35f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Phase != 0 || _latched) return;

        _latched = true;
        target.AddBuff(BuffID.Poisoned, 180);
        Projectile.ai[0] = 2f;
        Projectile.ai[1] = target.whoAmI + 1;
        Projectile.velocity = Vector2.Zero;
        Projectile.tileCollide = false;
        Projectile.timeLeft = Math.Min(Projectile.timeLeft, 600);
        Projectile.netUpdate = true;

        BattleEffects.Play("Chitin", target.Center, 0.54f, 0.08f, 3);
        ArsenalFx.DirectionalSparks(target.Center, -Projectile.oldVelocity, DustID.CursedTorch, 6, 3.8f, 0.9f, 0.95f);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Phase != 0)
            return false;

        Projectile.velocity = Vector2.Zero;
        Projectile.tileCollide = false;

        if (Projectile.owner == Main.myPlayer)
        {
            Projectile.ai[0] = 1f;
            Projectile.timeLeft = Math.Min(Projectile.timeLeft, 600);
            Projectile.netUpdate = true;

            BattleEffects.Play("Chitin", Projectile.Center, 0.48f, -0.18f, 3);
            ArsenalFx.DirectionalSparks(Projectile.Center, -oldVelocity, DustID.CursedTorch, 5, 3.2f, 1.0f, 0.9f);
        }
        else
        {
            _remoteTileStopped = true;
        }
        return false;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.DistanceSQ(Projectile.Center) > 1900f * 1900f)
        {
            _silentDissolve = true;
            Projectile.Kill();
            return;
        }

        if (Phase == 0)
        {
            if (_remoteTileStopped)
            {
                Projectile.tileCollide = false;
                Projectile.velocity = Vector2.Zero;
            }
            else
            {
                Projectile.velocity.Y = MathF.Min(15.5f, Projectile.velocity.Y + 0.27f);
                Projectile.rotation += Projectile.velocity.X * 0.045f;
                if (!Main.dedServ && Main.rand.NextBool(BattleEffects.Reduced ? 5 : 3))
                {
                    ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.CursedTorch, 1, 1.8f, 0.5f, 0.85f);
                }
            }
        }
        else
        {
            Projectile.tileCollide = false;
            Projectile.velocity = Vector2.Zero;
            Projectile.localAI[1]++;

            if (!_ripeChimed && IsOverripe)
            {
                _ripeChimed = true;
                if (Projectile.owner == Main.myPlayer)
                    BattleEffects.Play("Ready", Projectile.Center, 0.28f, -0.22f, 2);
            }

            if (Phase == 2)
            {
                int idx = LatchedNpc;
                if (idx >= 0 && idx < Main.maxNPCs && Main.npc[idx].active && !Main.npc[idx].friendly && Main.npc[idx].life > 0)
                {
                    NPC host = Main.npc[idx];
                    float ox = ArsenalFx.HashSigned(Projectile.identity * 17) * MathF.Min(14f, host.width * 0.3f);
                    float oy = ArsenalFx.HashSigned(Projectile.identity * 31) * MathF.Min(14f, host.height * 0.3f);
                    Projectile.Center = host.Center + new Vector2(ox, oy);
                }
                else if (DetonationMode == 0 && Projectile.owner == Main.myPlayer)
                {
                    // Host died: rupture immediately!
                    Projectile.timeLeft = 1;
                    Projectile.netUpdate = true;
                }
            }
        }

        if (!Main.dedServ)
        {
            float flash = BattleEffects.Flash;
            float intensity = DetonationMode > 0 ? 0.85f : IsOverripe ? 0.55f : 0.28f;
            Lighting.AddLight(Projectile.Center, 0.45f * intensity * flash, 0.72f * intensity * flash, 0.22f * intensity * flash);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (_silentDissolve || _detonated)
            return;

        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
            return;

        _detonated = true;

        if (Projectile.owner != Main.myPlayer)
            return;

        bool overripe = IsOverripe;
        int mode = DetonationMode;
        int latchedHost = (Phase == 2 && LatchedNpc >= 0 && LatchedNpc < Main.maxNPCs && Main.npc[LatchedNpc].active) ? LatchedNpc + 1 : 0;

        float dmgMult = overripe ? 1.10f : 0.85f;
        if (mode == 1) dmgMult *= 1.22f;
        else if (mode >= 2) dmgMult *= 1.36f;
        dmgMult = MathF.Min(dmgMult, 1.55f);

        int blastDamage = Math.Max(1, (int)(Projectile.damage * dmgMult));
        var src = Projectile.GetSource_Death();
        Projectile.NewProjectile(
            src,
            Projectile.Center,
            Vector2.Zero,
            ModContent.ProjectileType<BroodBlastProj>(),
            blastDamage,
            Projectile.knockBack * (overripe ? 1.25f : 1.0f),
            Projectile.owner,
            overripe ? 1f : 0f,
            mode,
            latchedHost
        );

        // Overripe or Brood Rupture finale scatters 3 short-range caustic bio-globs
        if (overripe || mode >= 2)
        {
            int globDmg = Math.Max(1, (int)(Projectile.damage * 0.22f));
            for (int i = -1; i <= 1; i++)
            {
                Vector2 gVel = new Vector2(i * 4.4f + Main.rand.NextFloat(-0.9f, 0.9f), -5.6f - MathF.Abs(i) * 0.8f);
                Projectile.NewProjectile(
                    src,
                    Projectile.Center - Vector2.UnitY * 6f,
                    gVel,
                    ModContent.ProjectileType<BroodGlobProj>(),
                    globDmg,
                    2.5f,
                    Projectile.owner,
                    latchedHost
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Texture2D tex = TrophyAssets.Ready(TrophyAssets.SporeNestTex);
        if (tex == null) return false;

        float ripenFrac = Math.Clamp(Projectile.localAI[1] / BroodMortar.RipenTicks, 0f, 1f);
        bool armed = DetonationMode > 0;
        float throbSpeed = armed ? 0.65f : IsOverripe ? 0.24f : 0.12f;
        float throb = MathF.Sin(Main.GameUpdateCount * throbSpeed + Projectile.whoAmI);
        float scale = (Phase == 0 ? 0.44f : MathHelper.Lerp(0.46f, 0.60f, ripenFrac)) + throb * (armed ? 0.08f : 0.04f);

        Vector2 pos = ArsenalFx.Snap2(Projectile.Center);

        // Compact blast-radius & ripening cue once anchored/latched
        if (Phase >= 1)
        {
            float flash = BattleEffects.Flash;
            if (armed)
            {
                float r = 24f + (16 - Math.Min(16, Projectile.timeLeft)) * 2.2f;
                ArsenalFx.ShockRing(pos, r, TrophyArt.BroodCrimson, TrophyArt.BroodCore, 2f, 12, 0.9f * flash);
            }
            else if (IsOverripe)
            {
                float ringR = 20f + throb * 3f;
                ArsenalFx.ShockRing(pos, ringR, TrophyArt.BroodChitin, TrophyArt.BroodAcidBright, 2f, 12, 0.55f * flash);
            }
            else if (Projectile.owner == Main.myPlayer)
            {
                ArsenalFx.PixelBar(pos + Vector2.UnitY * 18f, ripenFrac, TrophyArt.BroodCrimson, TrophyArt.BroodAcidBright, false, 12f);
            }
        }

        Color tint = armed
            ? Color.Lerp(Color.White, TrophyArt.BroodCrimson, 0.55f)
            : IsOverripe
                ? Color.Lerp(lightColor, TrophyArt.BroodAcidBright, 0.42f)
                : Color.Lerp(lightColor, TrophyArt.BroodBone, 0.22f);

        Main.EntitySpriteDraw(
            tex,
            pos - Main.screenPosition,
            null,
            tint,
            Phase == 0 ? Projectile.rotation : 0f,
            tex.Size() * 0.5f,
            scale,
            SpriteEffects.None,
            0f
        );

        // Glowing central spore pustule eye
        Color coreCol = armed ? TrophyArt.BroodCore : IsOverripe ? TrophyArt.BroodAcidBright : TrophyArt.BroodCrimson;
        ArsenalFx.PixelRect(pos, 6f, 6f, 0f, TrophyArt.BroodInk);
        ArsenalFx.PixelRect(pos, 2f, 2f, 0f, coreCol);
        return false;
    }
}

/// <summary>
/// Single-tick authoritative corrosive blast spawned by BroodPodProj on detonation.
/// Respects terrain line-of-sight (CanHitLine) for splash while always hitting its latched host.
/// ai[0]: 1 = Overripe, 0 = Fresh; ai[1]: detonation mode (0 normal, 1 synaptic, 2 rupture finale); ai[2]: latched host index + 1
/// </summary>
public sealed class BroodBlastProj : ModProjectile
{
    private const int TotalLife = 16;

    public override string Texture => "Warhammer40kMod/Content/NPCs/Bosses/BlightBud";

    private bool Overripe => Projectile.ai[0] > 0.5f;
    private int DetonationMode => (int)Projectile.ai[1];
    private int LatchedIndex => (int)Projectile.ai[2] - 1;
    private float BlastRadius => (Overripe ? 124f : 96f) + (DetonationMode >= 2 ? 24f : DetonationMode == 1 ? 14f : 0f);

    public override void SetDefaults()
    {
        Projectile.width = 296;
        Projectile.height = 296;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = -1;
        Projectile.timeLeft = TotalLife;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => Projectile.timeLeft == TotalLife - 1 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float r = BlastRadius;
        if (Projectile.Center.DistanceSQ(targetHitbox.ClosestPointInRect(Projectile.Center)) > r * r)
            return false;

        // Latched host always receives detonation even while phasing inside solid terrain
        int latched = LatchedIndex;
        if (latched >= 0 && latched < Main.maxNPCs && Main.npc[latched].active && Main.npc[latched].Hitbox == targetHitbox)
            return true;

        return Collision.CanHitLine(Projectile.Center, 2, 2, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);
    }

    public override void AI()
    {
        if (Projectile.timeLeft == TotalLife)
        {
            Projectile.ArmorPenetration = 14 + (Overripe ? 12 : 0) + (DetonationMode >= 2 ? 6 : 0);
            float pitch = DetonationMode >= 2 ? -0.26f : Overripe ? -0.12f : 0.06f;
            BattleEffects.Play("Burst", Projectile.Center, Overripe ? 0.68f : 0.54f, pitch, 4);
            if (Overripe || DetonationMode >= 2)
                BattleEffects.Play("Overload", Projectile.Center, 0.42f, -0.14f, 2);

            BattleEffects.Kick(Projectile.Center, DetonationMode >= 2 ? 4.4f : Overripe ? 3.2f : 2.1f);
            if (!Main.dedServ)
            {
                BattleEffects.Burst(Projectile.Center, Overripe ? TrophyArt.BroodAcidBright : TrophyArt.BroodCrimson, Overripe ? 16 : 10, 6.2f);
                ArsenalFx.DirectionalSparks(Projectile.Center, -Vector2.UnitY, DustID.CursedTorch, Overripe ? 10 : 6, 5.5f, 1.4f, 1.15f, gravity: true);
            }
        }

        if (!Main.dedServ)
        {
            float fade = Projectile.timeLeft / (float)TotalLife * BattleEffects.Flash;
            Lighting.AddLight(Projectile.Center, 0.52f * fade, 0.88f * fade, 0.24f * fade);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Venom, Overripe ? 300 : 210);
        if (Overripe || DetonationMode >= 1)
            target.AddBuff(BuffID.Ichor, 180);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        TrophyArt.DrawBroodBlast(Projectile.Center, BlastRadius, Projectile.timeLeft, TotalLife, Overripe, DetonationMode, Projectile.whoAmI * 41);
        return false;
    }
}

/// <summary>
/// Short-range caustic bio-shrapnel droplet ejected from Overripe or Brood Rupture explosions.
/// ai[0]: latched host index + 1 (brief launch clearance so droplets visibly scatter instead of triple-stacking on frame 1)
/// </summary>
public sealed class BroodGlobProj : ModProjectile
{
    public override string Texture => "Warhammer40kMod/Content/NPCs/Bosses/BlightBud";

    private int IgnoredHost => (int)Projectile.ai[0] - 1;

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 36;
        Projectile.tileCollide = true;
        Projectile.ArmorPenetration = 16;
    }

    public override bool? CanHitNPC(NPC target)
    {
        if (Projectile.timeLeft > 26 && IgnoredHost >= 0 && target.whoAmI == IgnoredHost)
            return false;
        return null;
    }

    public override void AI()
    {
        Projectile.velocity.Y = MathF.Min(12f, Projectile.velocity.Y + 0.32f);
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ && Main.rand.NextBool(BattleEffects.Reduced ? 5 : 3))
        {
            ArsenalFx.DirectionalSparks(Projectile.Center, -Projectile.velocity, DustID.CursedTorch, 1, 1.4f, 0.5f, 0.8f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Venom, 120);
        ArsenalFx.DirectionalSparks(target.Center, Projectile.velocity, DustID.CursedTorch, 4, 3.2f, 0.8f, 0.9f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ) return false;
        Vector2 p = ArsenalFx.Snap2(Projectile.Center);
        Vector2 tail = p - Projectile.velocity.SafeNormalize(Vector2.UnitX) * 6f;
        ArsenalFx.PixelLine(tail, p, TrophyArt.BroodInk, 8f);
        ArsenalFx.PixelLine(tail, p, TrophyArt.BroodAcidMid, 4f);
        ArsenalFx.PixelRect(p, 4f, 4f, 0f, TrophyArt.BroodAcidBright);
        return false;
    }
}
