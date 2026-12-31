using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Victory-gated endgame functional accessory awarded upon defeating the Velvet Nave final avatar.
/// Grants endgame combat mobility/power plus the "Silent Cadence" executioner-trace mechanic
/// and "Null-Grace Ward" defensive cadence counter.
/// </summary>
public sealed class VelvetSilencerDiapason : ModItem
{
    public override string Texture => "Warhammer40kMod/Content/Items/Relics/SirenPearl";

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
    }

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.accessory = true;
        Item.defense = 8;
        Item.rare = ItemRarityID.Purple;
        Item.value = Item.sellPrice(gold: 22);
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        player.GetDamage(DamageClass.Generic) += 0.14f;
        player.GetCritChance(DamageClass.Generic) += 10f;
        player.moveSpeed += 0.16f;
        player.runAcceleration *= 1.15f;
        player.buffImmune[BuffID.Silenced] = true;
        player.buffImmune[BuffID.Confused] = true;

        var vp = player.GetModPlayer<VelvetPlayer>();
        vp.HasDiapason = true;
        vp.HideDiapasonVisual = hideVisual;
    }

    public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame,
        Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        Vector2 center = position - origin * scale + frame.Size() * (0.5f * scale);
        VelvetArt.DrawRelicIcon(spriteBatch, center, drawColor, 0f, scale * 1.15f);
        return false;
    }

    public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor,
        ref float rotation, ref float scale, int whoAmI)
    {
        VelvetArt.DrawRelicIcon(spriteBatch, Item.Center - Main.screenPosition, lightColor, rotation, scale * 1.15f);
        return false;
    }
}

/// <summary>
/// Defensive & offensive surge granted by Silencer's Velvet Diapason Null-Grace Ward.
/// </summary>
public sealed class VelvetCadenceBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.endurance += 0.18f;
        player.moveSpeed += 0.25f;
        player.GetCritChance(DamageClass.Generic) += 12f;
    }
}

/// <summary>
/// Positive spatial-rhythm momentum granted when smoothly passing through a Visual Pulse Wave Safe Gap.
/// </summary>
public sealed class VelvetInStepBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.GetDamage(DamageClass.Generic) += 0.12f;
        player.moveSpeed += 0.12f;
    }
}

/// <summary>
/// Tracks Silencer's Velvet Diapason cadence hits, Null-Grace Ward cooldown, and spatial-rhythm visual shimmer.
/// </summary>
public sealed class VelvetPlayer : ModPlayer
{
    internal bool HasDiapason;
    internal bool HideDiapasonVisual;
    internal int CadenceTick;
    internal int InStepFlash;

    private int _hitCounter;
    private int _traceCooldown;
    private int _wardCooldown;

    public override void ResetEffects()
    {
        HasDiapason = false;
        HideDiapasonVisual = false;
    }

    public override void PostUpdate()
    {
        CadenceTick = (CadenceTick + 1) % 72; // 1.2s visual rhythm cycle
        if (_traceCooldown > 0) _traceCooldown--;
        if (_wardCooldown > 0) _wardCooldown--;
        if (InStepFlash > 0) InStepFlash--;
    }

    internal void NotifySafeGapPass()
    {
        InStepFlash = 24;
        Player.AddBuff(ModContent.BuffType<VelvetInStepBuff>(), 180);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!HasDiapason || Player.whoAmI != Main.myPlayer || _traceCooldown > 0)
            return;
        if (target.friendly || target.lifeMax <= 5)
            return;

        _hitCounter++;
        // Triggers every 4th hit OR whenever landing an attack cleanly on the visual Cadence beat!
        bool onBeat = CadenceTick <= 10 || CadenceTick >= 64;
        if (_hitCounter < 4 && !onBeat)
            return;

        _hitCounter = 0;
        _traceCooldown = 28; // Hard cap against rapid multi-hit spam

        float ang = (target.Center - Player.Center).ToRotation() + (Main.rand.NextBool() ? 0.55f : -0.55f);
        Vector2 dir = ang.ToRotationVector2();
        Vector2 start = target.Center - dir * 82f;
        Vector2 end = target.Center + dir * 82f;
        int traceDmg = Math.Clamp((int)MathF.Round(damageDone * 0.65f), 25, 420);

        Projectile.NewProjectile(
            Player.GetSource_FromThis("VelvetDiapason"),
            start,
            Vector2.Zero,
            ModContent.ProjectileType<VelvetRelicTraceProj>(),
            traceDmg,
            2f,
            Player.whoAmI,
            end.X,
            end.Y
        );
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (!HasDiapason || Player.whoAmI != Main.myPlayer || _wardCooldown > 0)
            return;
        if (info.Damage < Player.statLifeMax2 * 0.15f)
            return;

        _wardCooldown = 600; // 10s internal cooldown
        Player.AddBuff(ModContent.BuffType<VelvetCadenceBuff>(), 150);

        // Fire 2 retaliatory Silencer Shards outward without touching any unrelated projectiles
        int shardDmg = Math.Max(60, (int)Player.GetTotalDamage(DamageClass.Generic).ApplyTo(125f));
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 vel = new Vector2(side * 9f, -6f);
            Projectile.NewProjectile(
                Player.GetSource_FromThis("VelvetDiapason"),
                Player.Center,
                vel,
                ModContent.ProjectileType<VelvetRelicShardProj>(),
                shardDmg,
                3f,
                Player.whoAmI
            );
        }
    }
}

/// <summary>
/// Subtle 2x2 diegetic visual Cadence Arc around wearers of Silencer's Velvet Diapason
/// (and brief mint-gold shimmer when stepping cleanly through a Safe Gap).
/// Uses drawInfo.DrawDataCache cleanly without touching SpriteBatch state.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class VelvetCadenceDrawLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.Head);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (Main.dedServ || drawInfo.headOnlyRender || drawInfo.shadow != 0f)
            return false;
        Player p = drawInfo.drawPlayer;
        if (p.dead || p.ghost || p.invis) return false;
        var vp = p.GetModPlayer<VelvetPlayer>();
        return (vp.HasDiapason && !vp.HideDiapasonVisual) || vp.InStepFlash > 0;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var vp = p.GetModPlayer<VelvetPlayer>();
        Vector2 center = VelvetConst.Snap2(p.Center) - Main.screenPosition;
        Texture2D px = TextureAssets.MagicPixel.Value;
        float flash = BattleEffects.Flash;

        if (vp.HasDiapason && !vp.HideDiapasonVisual)
        {
            float frac = vp.CadenceTick / 72f;
            bool onBeat = vp.CadenceTick <= 10 || vp.CadenceTick >= 64;
            float ang = frac * MathHelper.TwoPi;
            Vector2 pip = center + ang.ToRotationVector2() * 28f;
            Color col = (onBeat ? VelvetPalette.LanceGold : VelvetPalette.VelvetBright) * (0.72f * flash + 0.18f);

            drawInfo.DrawDataCache.Add(new DrawData(px, pip, new Rectangle(0, 0, 1, 1),
                VelvetPalette.InkDark * 0.85f, 0f, new Vector2(0.5f, 0.5f), new Vector2(6f, 6f), SpriteEffects.None, 0));
            drawInfo.DrawDataCache.Add(new DrawData(px, pip, new Rectangle(0, 0, 1, 1),
                col, 0f, new Vector2(0.5f, 0.5f), new Vector2(2f, 2f), SpriteEffects.None, 0));
        }

        if (vp.InStepFlash > 0)
        {
            float t = vp.InStepFlash / 24f;
            float r = MathHelper.Lerp(38f, 20f, t);
            for (int i = 0; i < 4; i++)
            {
                float a = i * MathHelper.PiOver2 + t * 1.4f;
                Vector2 pt = center + a.ToRotationVector2() * r;
                drawInfo.DrawDataCache.Add(new DrawData(px, pt, new Rectangle(0, 0, 1, 1),
                    VelvetPalette.SafeMint * (t * 0.9f), 0f, new Vector2(0.5f, 0.5f), new Vector2(4f, 4f), SpriteEffects.None, 0));
            }
        }
    }
}
