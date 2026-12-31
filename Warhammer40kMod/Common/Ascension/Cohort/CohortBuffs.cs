using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Base buff for Cohort summons (both minions and sentries).
/// Keeps buff active while at least one owned unit of the matching type exists;
/// canceling the buff dismisses all units of that type cleanly across SP and MP.
/// Draws a distinct 2px-snapped emblem per weapon in the buff bar.
/// </summary>
public abstract class CohortSummonBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    protected abstract int WeaponIndex { get; }
    protected abstract int UnitProjectileType { get; }

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
        Main.buffNoTimeDisplay[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        if (player.ownedProjectileCounts[UnitProjectileType] > 0)
        {
            player.buffTime[buffIndex] = 18000;
        }
        else if (player.whoAmI == Main.myPlayer || player.buffTime[buffIndex] <= 1)
        {
            player.DelBuff(buffIndex);
            buffIndex--;
        }
    }

    public override bool PreDraw(SpriteBatch spriteBatch, int buffIndex, ref BuffDrawParams drawParams)
    {
        CohortArt.DrawBuffEmblem(spriteBatch, WeaponIndex, drawParams.Position, drawParams.DrawColor);
        return false;
    }
}

public sealed class CohortBuff70 : CohortSummonBuff
{
    protected override int WeaponIndex => 0;
    protected override int UnitProjectileType => ModContent.ProjectileType<CohortUnit70>();
}

public sealed class CohortBuff71 : CohortSummonBuff
{
    protected override int WeaponIndex => 1;
    protected override int UnitProjectileType => ModContent.ProjectileType<CohortUnit71>();
}

public sealed class CohortBuff72 : CohortSummonBuff
{
    protected override int WeaponIndex => 2;
    protected override int UnitProjectileType => ModContent.ProjectileType<CohortUnit72>();
}

public sealed class CohortBuff73 : CohortSummonBuff
{
    protected override int WeaponIndex => 3;
    protected override int UnitProjectileType => ModContent.ProjectileType<CohortUnit73>();
}

public sealed class CohortBuff74 : CohortSummonBuff
{
    protected override int WeaponIndex => 4;
    protected override int UnitProjectileType => ModContent.ProjectileType<CohortUnit74>();
}

public sealed class CohortBuff75 : CohortSummonBuff
{
    protected override int WeaponIndex => 5;
    protected override int UnitProjectileType => ModContent.ProjectileType<CohortUnit75>();
}

public sealed class CohortBuff76 : CohortSummonBuff
{
    protected override int WeaponIndex => 6;
    protected override int UnitProjectileType => ModContent.ProjectileType<CohortUnit76>();
}

public sealed class CohortBuff77 : CohortSummonBuff
{
    protected override int WeaponIndex => 7;
    protected override int UnitProjectileType => ModContent.ProjectileType<CohortUnit77>();
}

public sealed class CohortBuff78 : CohortSummonBuff
{
    protected override int WeaponIndex => 8;
    protected override int UnitProjectileType => ModContent.ProjectileType<CohortUnit78>();
}

public sealed class CohortBuff79 : CohortSummonBuff
{
    protected override int WeaponIndex => 9;
    protected override int UnitProjectileType => ModContent.ProjectileType<CohortUnit79>();
}

public sealed class CohortBuff80 : CohortSummonBuff
{
    protected override int WeaponIndex => 10;
    protected override int UnitProjectileType => ModContent.ProjectileType<CohortUnit80>();
}

public sealed class CohortBuff81 : CohortSummonBuff
{
    protected override int WeaponIndex => 11;
    protected override int UnitProjectileType => ModContent.ProjectileType<CohortUnit81>();
}

/// <summary>
/// Brief defensive ward granted by SealWeapon73's Interlocking Barrier Pulse.
/// </summary>
public sealed class CohortWardBuff : ModBuff
{
    public override string Texture => "Warhammer40kMod/Content/Buffs/IronHalo";

    public override void SetStaticDefaults()
    {
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.statDefense += 8;
        player.endurance += 0.05f;
    }

    public override bool PreDraw(SpriteBatch spriteBatch, int buffIndex, ref BuffDrawParams drawParams)
    {
        CohortArt.DrawBuffEmblem(spriteBatch, 12, drawParams.Position, drawParams.DrawColor);
        return false;
    }
}
