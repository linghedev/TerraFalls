using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Graphics;

namespace Warhammer40kMod.Common.Ascension;

public sealed class ApothecaryGeneSurgeBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/ChainsawBleed";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        var ap = player.GetModPlayer<ApothecaryPlayer>();
        int tier = Math.Max(1, ap.GetTier(ApothecaryTrack.Gene));
        player.lifeRegen += 8 + tier * 6;
        player.endurance += 0.12f;
        player.buffImmune[BuffID.Poisoned] = true;
        player.buffImmune[BuffID.Bleeding] = true;
        player.buffImmune[BuffID.Chilled] = true;
        player.buffImmune[BuffID.BrokenArmor] = true;
    }
}

public sealed class ApothecaryFurnaceCooldownBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/PlasmaOverheat";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
    }
}

public sealed class ApothecaryReflexBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        var ap = player.GetModPlayer<ApothecaryPlayer>();
        int tier = Math.Max(1, ap.GetTier(ApothecaryTrack.Melee));
        player.GetAttackSpeed(DamageClass.Melee) += 0.10f + tier * 0.04f;
        player.GetDamage(DamageClass.Melee) += 0.08f + tier * 0.03f;
    }
}

public sealed class ApothecaryOverdriveBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/PlasmaOverheat";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        var ap = player.GetModPlayer<ApothecaryPlayer>();
        int tier = Math.Max(1, ap.GetTier(ApothecaryTrack.Implant));
        player.GetDamage(DamageClass.Ranged) += 0.09f + tier * 0.03f;
        player.GetDamage(DamageClass.Summon) += 0.09f + tier * 0.03f;
        player.GetCritChance(DamageClass.Generic) += 6 + tier * 2;
        player.statDefense += 4 + tier * 2;
    }
}

public sealed class ApothecaryPsyAegisBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        var ap = player.GetModPlayer<ApothecaryPlayer>();
        int tier = Math.Max(1, ap.GetTier(ApothecaryTrack.Psy));
        player.statDefense += 6 + tier * 3;
        player.endurance += 0.10f;
        player.noKnockback = true;
    }
}

public sealed class ApothecarySunderedDebuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/ChainsawBleed";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
    }

    public override void Update(NPC npc, ref int buffIndex)
    {
        npc.GetGlobalNPC<ApothecaryGlobalNPC>().Sundered = true;
    }
}

public sealed class ApothecaryAuspexDebuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
    }

    public override void Update(NPC npc, ref int buffIndex)
    {
        npc.GetGlobalNPC<ApothecaryGlobalNPC>().AuspexLocked = true;
    }
}

public sealed class ApothecaryPrescienceDebuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/PlasmaOverheat";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
    }

    public override void Update(NPC npc, ref int buffIndex)
    {
        npc.GetGlobalNPC<ApothecaryGlobalNPC>().PrescienceMarked = true;
    }
}

public sealed class ApothecaryGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;

    internal bool Sundered;
    internal bool AuspexLocked;
    internal bool PrescienceMarked;

    public override void ResetEffects(NPC npc)
    {
        Sundered = false;
        AuspexLocked = false;
        PrescienceMarked = false;
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (Sundered)
            modifiers.ArmorPenetration += 12f;
        if (AuspexLocked)
            modifiers.FinalDamage *= 1.10f;
        if (PrescienceMarked)
        {
            modifiers.ArmorPenetration += 10f;
            modifiers.FinalDamage *= 1.08f;
        }
    }

    public override void DrawEffects(NPC npc, ref Color drawColor)
    {
        if (Main.dedServ || Main.GameUpdateCount % (BattleEffects.Reduced ? 12 : 6) != 0)
            return;

        if (Sundered && Main.rand.NextBool(2))
        {
            var d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.Torch, 0f, -1.2f, 90, ApothecaryCatalog.MeleeTint, 0.9f);
            d.noGravity = true;
            d.noLight = BattleEffects.Reduced;
        }
        if (AuspexLocked && Main.rand.NextBool(2))
        {
            var d = Dust.NewDustDirect(npc.TopLeft, npc.width, 8, DustID.Electric, 0f, -0.8f, 90, ApothecaryCatalog.ImplantTint, 0.85f);
            d.noGravity = true;
            d.noLight = BattleEffects.Reduced;
        }
        if (PrescienceMarked && Main.rand.NextBool(2))
        {
            var d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.Shadowflame, 0f, -1f, 90, ApothecaryCatalog.PsyTint, 0.95f);
            d.noGravity = true;
            d.noLight = BattleEffects.Reduced;
        }
    }
}
