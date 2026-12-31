using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Combat;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.Ascension;

public enum EdgeWeaponId : byte
{
    None = 0,
    TrenchDirk = 34,
    BreacherMaul = 35,
    SabreBuckler = 36,
    PikeHalberd = 37,
    HookCleaver = 38,
    WingGlaives = 39,
    AegisLance = 40,
    PhaseScythe = 41,
    FurnaceFlail = 42,
    TempestNaginata = 43,
    SunAnvil = 44,
    VoidExecutioner = 45
}

public enum EdgeImpactStyle : byte
{
    ExposedSlash = 0,
    BreacherCrater = 1,
    RiposteCross = 2,
    PlungeShock = 3,
    HookRupture = 4,
    GaleScissor = 5,
    AegisCone = 6,
    PhaseShear = 7,
    FurnaceSlag = 8,
    TempestSever = 9,
    SolarGeyser = 10,
    VoidVerdict = 11
}

public enum EdgeGuardKind : byte
{
    None = 0,
    BreacherBrace = 1,
    BucklerParry = 2,
    AegisBulwark = 3,
    TempestIai = 4,
    SolarGuard = 5,
    VoidMirror = 6
}

public enum EdgeSwingMotion : byte
{
    DownSlash = 0,
    UpSlash = 1,
    Thrust = 2,
    HeavyOverhead = 3,
    WideCleave = 4,
    TwinWhirl = 5,
    DelayedSnap = 6,
    CrossFang = 7
}

internal static class EdgeUtil
{
    internal const string FallbackWeaponTex = "Warhammer40kMod/Content/Items/Weapons/PowerSword";

    internal static bool IsValidCombatTarget(NPC npc)
    {
        if (npc == null || !npc.active || npc.life <= 0)
            return false;
        if (npc.friendly || npc.townNPC || npc.immortal || npc.dontTakeDamage)
            return false;
        if (npc.CountsAsACritter || NPCID.Sets.CountsAsCritter[npc.type])
            return false;
        if (DoctrineTargetFilter.IsProvingGroundNpc(npc))
            return false;
        return npc.type == NPCID.TargetDummy || npc.lifeMax > 5;
    }

    internal static bool IsGrounded(Player player, int probeDepth = 6) =>
        Collision.SolidCollision(player.BottomLeft, player.width, probeDepth, acceptTopSurfaces: true);

    internal static Vector2 SafeVelocity(Player player, Vector2 desired, bool fallThrough = false)
    {
        float len = desired.Length();
        if (len > 15.2f)
            desired = desired * (15.2f / len);
        return Collision.TileCollision(player.position, desired, player.width, player.height,
            fallThrough, fallThrough, (int)player.gravDir);
    }

    internal static Vector2 FindGroundPoint(Vector2 start, int maxDepthPx = 128)
    {
        for (int dy = -12; dy <= maxDepthPx; dy += 4)
        {
            Vector2 probe = new(start.X, start.Y + dy);
            if (Collision.SolidCollision(probe - new Vector2(6f, 0f), 12, 8, acceptTopSurfaces: true))
                return probe;
        }
        return start;
    }

    internal static bool HasOwnedProj(Player player, int projType) =>
        player.ownedProjectileCounts[projType] > 0;

    internal static int ScaledDuration(Player player, Item item, int baseUseTime, float baseDur, int minTicks = 9, int maxTicks = 36)
    {
        float prefixScale = Math.Clamp(item.useAnimation / (float)Math.Max(1, baseUseTime), 0.55f, 1.50f);
        float speedScale = Math.Max(0.55f, player.GetTotalAttackSpeed(DamageClass.Melee));
        return Math.Clamp((int)MathF.Round(baseDur * prefixScale / speedScale), minTicks, maxTicks);
    }

    internal static int MeleeDamage(Player player, int fallback = 20)
    {
        int baseDmg = player.HeldItem != null && player.HeldItem.damage > 0 ? player.HeldItem.damage : fallback;
        return Math.Max(1, (int)player.GetTotalDamage(DamageClass.Melee).ApplyTo(baseDmg));
    }

    internal static float MeleeKnockback(Player player, float fallback = 6f) =>
        player.HeldItem != null && player.HeldItem.knockBack > 0f ? player.HeldItem.knockBack : fallback;

    internal static int SpawnImpact(
        IEntitySource source,
        Vector2 position,
        Vector2 direction,
        int damage,
        float knockback,
        int owner,
        EdgeImpactStyle style,
        float power = 1f,
        float extra = 0f)
    {
        if (owner != Main.myPlayer)
            return -1;
        Vector2 norm = direction.SafeNormalize(Vector2.UnitX);
        return Projectile.NewProjectile(
            source,
            position,
            norm * 0.01f,
            ModContent.ProjectileType<EdgeImpactProj>(),
            Math.Max(0, damage),
            knockback,
            owner,
            (float)style,
            Math.Clamp(power, 0.35f, 2.2f),
            extra
        );
    }

    internal static void DeflectHostileProjectiles(Player owner, Vector2 guardCenter, Vector2 guardDir, float radius, float coneCos, int counterDamage)
    {
        if (owner.whoAmI != Main.myPlayer)
            return;

        float rSq = radius * radius;
        Vector2 fwd = guardDir.SafeNormalize(Vector2.UnitX * owner.direction);
        int deflected = 0;

        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (deflected >= 6)
                break;
            if (!p.hostile || p.friendly || p.damage <= 0)
                continue;
            if (p.width > 52 || p.height > 52)
                continue;

            Vector2 toProj = p.Center - guardCenter;
            float dSq = toProj.LengthSquared();
            if (dSq > rSq || dSq < 1f)
                continue;

            Vector2 dirTo = toProj / MathF.Sqrt(dSq);
            if (Vector2.Dot(dirTo, fwd) < coneCos)
                continue;

            // Safely neutralize small hostile bolts on deflection (client/SP safe without breaking boss lasers)
            if (p.TryGetGlobalProjectile<ShotOrigin>(out var origin))
                origin.Canceled = true;
            p.Kill();
            deflected++;

            if (!Main.dedServ)
            {
                BattleEffects.Play("Lock", p.Center, 0.44f, 0.28f, 2);
                ArsenalFx.DirectionalSparks(p.Center, fwd, DustID.Electric, 6, 4.4f, 0.7f, 1.0f);
            }
        }
    }
}

public abstract class EdgeWeaponBase : ModItem
{
    public override string Texture => ArmorySprites.WeaponPath((int)WeaponId);

    public abstract EdgeWeaponId WeaponId { get; }
    protected abstract int BaseUseTime { get; }

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    protected void ConfigureWeapon(int size, int damage, int useTime, float knockback, int armorPen, int rarity, int gold, int silver = 0, bool autoReuse = true)
    {
        Item.width = size;
        Item.height = size;
        Item.damage = damage;
        Item.DamageType = DamageClass.Melee;
        Item.useTime = useTime;
        Item.useAnimation = useTime;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.knockBack = knockback;
        Item.ArmorPenetration = armorPen;
        Item.rare = rarity;
        Item.value = Item.sellPrice(gold: gold, silver: silver);
        Item.UseSound = null;
        Item.autoReuse = autoReuse;
        Item.shoot = ModContent.ProjectileType<EdgeSwingProj>();
        Item.shootSpeed = 1f;
    }

    public override bool MeleePrefix() => true;
    public override bool AltFunctionUse(Player player) => true;

    protected virtual bool IsWeaponBusy(Player player) =>
        EdgeUtil.HasOwnedProj(player, ModContent.ProjectileType<EdgeSwingProj>()) ||
        EdgeUtil.HasOwnedProj(player, ModContent.ProjectileType<EdgeChargeProj>()) ||
        EdgeUtil.HasOwnedProj(player, ModContent.ProjectileType<EdgeGuardProj>()) ||
        EdgeUtil.HasOwnedProj(player, ModContent.ProjectileType<EdgePlungeProj>());

    public override bool CanUseItem(Player player)
    {
        if (IsWeaponBusy(player))
            return false;
        return base.CanUseItem(player);
    }

    protected virtual string GetDynamicStatusKey(EdgePlayer ep, out Color color)
    {
        color = EdgeArt.SteelBright;
        return null;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Main.gameMenu || Main.dedServ || !Main.LocalPlayer.active)
            return;

        EdgePlayer ep = Main.LocalPlayer.GetModPlayer<EdgePlayer>();
        string key = GetDynamicStatusKey(ep, out Color col);
        if (!string.IsNullOrEmpty(key))
        {
            tooltips.Add(new TooltipLine(Mod, "EdgeStatus", Words.Text(key)) { OverrideColor = col });
        }
    }

    public override bool PreDrawInInventory(
        SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor,
        Vector2 origin, float scale)
    {
        Vector2 center = position + (frame.Size() * 0.5f - origin) * scale;
        EdgeArt.DrawWeaponIcon(spriteBatch, WeaponId, center, drawColor, -MathHelper.PiOver4, scale);
        return false;
    }

    public override bool PreDrawInWorld(
        SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
    {
        EdgeArt.DrawWeaponIcon(spriteBatch, WeaponId, Item.Center - Main.screenPosition, lightColor, rotation - MathHelper.PiOver4, scale);
        return false;
    }
}

public sealed class EdgeExposedBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/ChainsawBleed";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(NPC npc, ref int buffIndex)
    {
        npc.GetGlobalNPC<EdgeGlobalNPC>().Exposed = true;
    }
}

public sealed class EdgeSunderBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/PlasmaOverheat";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(NPC npc, ref int buffIndex)
    {
        npc.GetGlobalNPC<EdgeGlobalNPC>().Sundered = true;
    }
}

public sealed class EdgeDoomBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(NPC npc, ref int buffIndex)
    {
        npc.GetGlobalNPC<EdgeGlobalNPC>().Doomed = true;
    }
}

public sealed class EdgeGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;

    public bool Exposed;
    public bool Sundered;
    public bool Doomed;
    public int HookMarkTicks;

    public override void ResetEffects(NPC npc)
    {
        Exposed = false;
        Sundered = false;
        Doomed = false;
        if (HookMarkTicks > 0)
            HookMarkTicks--;
    }

    public override void UpdateLifeRegen(NPC npc, ref int damage)
    {
        if (Sundered)
        {
            if (npc.lifeRegen > 0) npc.lifeRegen = 0;
            npc.lifeRegen -= 44;
            if (damage < 6) damage = 6;
        }
        if (Doomed)
        {
            if (npc.lifeRegen > 0) npc.lifeRegen = 0;
            npc.lifeRegen -= 88;
            if (damage < 12) damage = 12;
        }
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (Sundered)
            modifiers.ArmorPenetration += 16;
    }

    public override void ModifyHitByItem(NPC npc, Player player, Item item, ref NPC.HitModifiers modifiers)
    {
        if (!item.DamageType.CountsAsClass(DamageClass.Melee))
            return;
        if (Exposed)
            modifiers.SourceDamage *= 1.16f;
        if (Doomed)
            modifiers.ArmorPenetration += 22;
    }

    public override void ModifyHitByProjectile(NPC npc, Projectile projectile, ref NPC.HitModifiers modifiers)
    {
        if (!projectile.DamageType.CountsAsClass(DamageClass.Melee))
            return;
        if (Exposed)
            modifiers.SourceDamage *= 1.16f;
        if (Doomed)
            modifiers.ArmorPenetration += 22;
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || !npc.active)
            return;

        Vector2 top = new(npc.Center.X, npc.Top.Y - 12f);

        if (Exposed)
        {
            // Amber exposed cross-pip mark
            EdgeArt.DrawUiDiamond(spriteBatch, top - screenPos, 8f, EdgeArt.InkDark, EdgeArt.AccentAmber);
            top.Y -= 12f;
        }
        if (Sundered)
        {
            // Molten magma sunder chevron
            EdgeArt.DrawUiDiamond(spriteBatch, top - screenPos, 10f, EdgeArt.InkDark, EdgeArt.AccentMagma);
            top.Y -= 12f;
        }
        if (Doomed)
        {
            // Void crown rift diamond
            EdgeArt.DrawUiDiamond(spriteBatch, top - screenPos, 12f, EdgeArt.InkDark, EdgeArt.AccentVoid);
        }
    }
}
