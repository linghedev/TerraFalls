using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using Warhammer40kMod.Common.Players;

namespace Warhammer40kMod.Common.Ascension;

[Autoload(Side = ModSide.Client)]
public sealed class RegaliaBackLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.BackAcc);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (!RegaliaDraw.ShouldDrawBase(in drawInfo))
            return false;
        Player p = drawInfo.drawPlayer;
        RegaliaSlots.Ensure(Mod);
        if (p.body != RegaliaSlots.Body)
            return false;
        return RegaliaCatalog.GetVisiblePieceFaction(p, 1) >= 0;
    }

    protected override void Draw(ref PlayerDrawSet source)
    {
        int id = RegaliaCatalog.GetVisiblePieceFaction(source.drawPlayer, 1);
        if (id >= 0) RegaliaPlates.Back(in source, id);
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class RegaliaLegsLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.Leggings);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (!RegaliaDraw.ShouldDrawBase(in drawInfo))
            return false;
        Player p = drawInfo.drawPlayer;
        RegaliaSlots.Ensure(Mod);
        if (p.legs != RegaliaSlots.Legs)
            return false;
        var armor = p.GetModPlayer<PowerArmor>();
        if (armor.IsDonning && armor.DonningTimer <= 9)
            return false;
        return RegaliaCatalog.GetVisiblePieceFaction(p, 2) >= 0;
    }

    protected override void Draw(ref PlayerDrawSet source)
    {
        int id = RegaliaCatalog.GetVisiblePieceFaction(source.drawPlayer, 2);
        if (id >= 0) RegaliaPlates.Legs(in source, id);
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class RegaliaBodyLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.Torso);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (!RegaliaDraw.ShouldDrawBase(in drawInfo))
            return false;
        Player p = drawInfo.drawPlayer;
        RegaliaSlots.Ensure(Mod);
        if (p.body != RegaliaSlots.Body)
            return false;
        return RegaliaCatalog.GetVisiblePieceFaction(p, 1) >= 0;
    }

    protected override void Draw(ref PlayerDrawSet source)
    {
        int id = RegaliaCatalog.GetVisiblePieceFaction(source.drawPlayer, 1);
        if (id >= 0) RegaliaPlates.Body(in source, id);
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class RegaliaHeadLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.FaceAcc);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (!RegaliaDraw.ShouldDrawBase(in drawInfo))
            return false;
        Player p = drawInfo.drawPlayer;
        RegaliaSlots.Ensure(Mod);
        if (p.head != RegaliaSlots.Head)
            return false;
        var armor = p.GetModPlayer<PowerArmor>();
        if (armor.IsDonning && armor.DonningTimer <= 27)
            return false;
        return RegaliaCatalog.GetVisiblePieceFaction(p, 0) >= 0;
    }

    protected override void Draw(ref PlayerDrawSet source)
    {
        int id = RegaliaCatalog.GetVisiblePieceFaction(source.drawPlayer, 0);
        if (id >= 0) RegaliaPlates.Head(in source, id);
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class RegaliaShoulderLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (!RegaliaDraw.ShouldDrawBase(in drawInfo))
            return false;
        Player p = drawInfo.drawPlayer;
        RegaliaSlots.Ensure(Mod);
        if (p.body != RegaliaSlots.Body)
            return false;
        return RegaliaCatalog.GetVisiblePieceFaction(p, 1) >= 0;
    }

    protected override void Draw(ref PlayerDrawSet source)
    {
        int id = RegaliaCatalog.GetVisiblePieceFaction(source.drawPlayer, 1);
        if (id >= 0) RegaliaPlates.Shoulder(in source, id);
    }
}
