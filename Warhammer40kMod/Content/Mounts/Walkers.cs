using Terraria;
using Terraria.ModLoader;
using Terraria.ID;
using Warhammer40kMod.Common.Players;

namespace Warhammer40kMod.Content.Mounts;

// Use vanilla mount collision, gravity, jumping, dismount and player networking.
// The visual body is a player layer, drawn from the same atlas as the descent.
public abstract class WalkerMount : ModMount
{
    protected abstract bool Heavy { get; }
    public override string Texture => "Warhammer40kMod/Assets/Walkers/" + (Heavy ? "ImperialKnight" : "Dreadnought");
    protected override string GetExtraTexture(MountTextureType textureType) =>
        textureType == MountTextureType.Back ? Texture : base.GetExtraTexture(textureType);

    public override void SetStaticDefaults()
    {
        var data = MountData;
        data.buff = Heavy ? ModContent.BuffType<KnightLink>() : ModContent.BuffType<DreadnoughtLink>();
        data.spawnDust = DustID.Smoke;
        data.heightBoost = Heavy ? 78 : 38;
        data.fallDamage = 0;
        data.runSpeed = Heavy ? 5.8f : 7.3f;
        data.dashSpeed = data.runSpeed;
        data.acceleration = Heavy ? .21f : .28f;
        data.jumpHeight = Heavy ? 17 : 15;
        data.jumpSpeed = Heavy ? 6.5f : 6.9f;
        data.constantJump = false;
        data.totalFrames = 10;
        data.playerYOffsets = new int[10];
        data.standingFrameCount = 1;
        data.standingFrameDelay = 12;
        data.runningFrameStart = 1;
        data.runningFrameCount = 6;
        data.runningFrameDelay = Heavy ? 7 : 5;
        data.inAirFrameStart = 3;
        data.inAirFrameCount = 1;
        data.inAirFrameDelay = 10;
        data.swimFrameCount = 1;
        data.swimFrameDelay = 10;
        data.idleFrameCount = 1;
        data.idleFrameDelay = 10;
        data.flyingFrameCount = 1;
        data.flyingFrameDelay = 10;
    }

    public override void SetMount(Player player, ref bool skipDust) => skipDust = true;
    public override void Dismount(Player player, ref bool skipDust) => skipDust = true;
}

public sealed class Dreadnought : WalkerMount
{
    protected override bool Heavy => false;
}

public sealed class ImperialKnight : WalkerMount
{
    protected override bool Heavy => true;
}

public abstract class CockpitLink : ModBuff
{
    protected abstract bool Heavy { get; }
    public override string Texture => "Warhammer40kMod/Content/Items/Support/" + (Heavy ? "KnightCore" : "DreadnoughtCore");

    public override void SetStaticDefaults()
    {
        Main.buffNoTimeDisplay[Type] = true;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        var pilot = player.GetModPlayer<WalkerPilot>();
        if (pilot.Driving && pilot.Heavy == Heavy)
            player.buffTime[buffIndex] = 10;
        else if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            player.DelBuff(buffIndex);
            buffIndex--;
        }
    }
}

public sealed class DreadnoughtLink : CockpitLink
{
    protected override bool Heavy => false;
}

public sealed class KnightLink : CockpitLink
{
    protected override bool Heavy => true;
}
