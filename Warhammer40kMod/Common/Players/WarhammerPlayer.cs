using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Warhammer40kMod.Content.Buffs;

namespace Warhammer40kMod.Common.Players;

public class WarhammerPlayer : ModPlayer
{
    public const float MaxPlasmaHeat = 100f;

    public float PlasmaHeat;
    public int HeatDecayDelay;
    public bool PlasmaOverheated;
    public bool ChainsawBleeding;

    public override void ResetEffects()
    {
        PlasmaOverheated = false;
        ChainsawBleeding = false;
    }

    public override void PostUpdate()
    {
        if (HeatDecayDelay > 0)
        {
            HeatDecayDelay--;
        }
        else if (PlasmaHeat > 0f)
        {
            float coolRate = PlasmaOverheated ? 0.85f : 0.48f;
            coolRate *= Player.GetModPlayer<Oaths.OathPlayer>().PlasmaCoolRateMultiplier;
            PlasmaHeat = Math.Max(0f, PlasmaHeat - coolRate);
        }

        if (PlasmaOverheated && Main.rand.NextBool(3))
        {
            int d = Dust.NewDust(Player.position, Player.width, Player.height, DustID.Electric, 0f, -1.2f, 100, Color.Cyan, 0.9f);
            Main.dust[d].noGravity = true;
        }
    }

    public override void UpdateBadLifeRegen()
    {
        if (PlasmaOverheated)
        {
            if (Player.lifeRegen > 0)
                Player.lifeRegen = 0;

            Player.lifeRegenTime = 0;
            Player.lifeRegen -= 12;
        }

        if (ChainsawBleeding)
        {
            if (Player.lifeRegen > 0)
                Player.lifeRegen = 0;

            Player.lifeRegenTime = 0;
            Player.lifeRegen -= 14;
        }
    }

    public bool AddPlasmaHeat(float amount, bool isOvercharge)
    {
        // Apply heat mitigation before reaching the overload threshold.
        PlasmaHeat += Player.GetModPlayer<Oaths.OathPlayer>().ApplyPlasmaHeatModifier(amount);
        HeatDecayDelay = 45;

        if (isOvercharge && PlasmaHeat >= MaxPlasmaHeat)
        {
            TriggerPlasmaMeltdown();
            return true;
        }

        PlasmaHeat = Math.Min(PlasmaHeat, MaxPlasmaHeat);
        return false;
    }

    private void TriggerPlasmaMeltdown()
    {
        PlasmaHeat = 0f;
        HeatDecayDelay = 60;
        Player.AddBuff(ModContent.BuffType<PlasmaOverheat>(), 240);

        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.25f, Volume = 1.1f }, Player.Center);

        for (int i = 0; i < 32; i++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(7f, 7f);
            int dustType = i % 2 == 0 ? DustID.Electric : DustID.Torch;
            int d = Dust.NewDust(Player.Center, 4, 4, dustType, vel.X, vel.Y, 60, Color.Cyan, 1.5f);
            Main.dust[d].noGravity = true;
        }

        if (Player.whoAmI == Main.myPlayer)
        {
            int selfDamage = Math.Max(25, Player.statLifeMax2 / 5);
            var reason = PlayerDeathReason.ByCustomReason(
                NetworkText.FromKey("Mods.Warhammer40kMod.DeathMessages.PlasmaOverheat", Player.name)
            );
            Player.Hurt(reason, selfDamage, 0, dodgeable: false);
        }
    }

    public override void OnRespawn()
    {
        PlasmaHeat = 0f;
        HeatDecayDelay = 0;
    }
}
