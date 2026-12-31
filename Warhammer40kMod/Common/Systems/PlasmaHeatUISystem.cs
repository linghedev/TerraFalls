using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Systems;

[Autoload(Side = ModSide.Client)]
public class PlasmaHeatUISystem : ModSystem
{
    private UserInterface _heatInterface;
    private PlasmaHeatBar _heatBar;
    private GameTime _lastTime;

    public override void Load()
    {
        _heatBar = new PlasmaHeatBar();
        _heatBar.Activate();
        _heatInterface = new UserInterface();
        _heatInterface.SetState(_heatBar);
    }

    public override void Unload()
    {
        _heatInterface?.SetState(null);
        _heatInterface = null;
        _heatBar = null;
        _lastTime = null;
    }

    public override void UpdateUI(GameTime gameTime)
    {
        _lastTime = gameTime;
        if (Main.gameMenu || Main.hideUI)
            return;

        _heatInterface?.Update(gameTime);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int resourceBarIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Resource Bars"));
        if (resourceBarIndex != -1)
        {
            layers.Insert(resourceBarIndex, new LegacyGameInterfaceLayer(
                "Warhammer40kMod: Plasma Heat Bar",
                () =>
                {
                    if (!Main.gameMenu && !Main.hideUI)
                        _heatInterface?.Draw(Main.spriteBatch, _lastTime ?? new GameTime());
                    return true;
                },
                InterfaceScaleType.UI));
        }
    }
}
