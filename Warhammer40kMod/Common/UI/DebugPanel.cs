using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.Systems;

namespace Warhammer40kMod.Common.UI;

[Autoload(Side = ModSide.Client)]
public class DebugPanelSystem : ModSystem
{
    private ModKeybind _key;
    private UserInterface _ui;
    private GameTime _time;

    public override void Load()
    {
        _key = KeybindLoader.RegisterKeybind(Mod, "DebugPanel", "O");
        _ui = new UserInterface();
    }

    public override void Unload()
    {
        if (TimeLocked) ToggleTimeLock();
        _ui = null;
        _key = null;
    }

    private bool _held;

    public override void OnWorldLoad()
    {
        _held = true;
    }

    internal void Close() => _ui?.SetState(null);
    internal bool Open => _ui?.CurrentState != null;

    internal void Toggle()
    {
        if (Main.netMode != NetmodeID.SinglePlayer || Main.LocalPlayer.dead || Main.LocalPlayer.ghost) return;
        Ascension.WarAtlas.Close();
        ModContent.GetInstance<ManualSystem>()?.Close();
        if (_ui.CurrentState == null)
        {
            LegionDebugApi.CloseUi();
            _ui.SetState(new ThreeFrontsDebugPanel(() => _ui.SetState(null)));
        }
        else
        {
            _ui.SetState(null);
        }
        Mod.Logger.Info($"Debug panel visible: {_ui.CurrentState != null}");
    }

    internal void OpenWrath()
    {
        if (Main.netMode != NetmodeID.SinglePlayer || Main.LocalPlayer.dead || Main.LocalPlayer.ghost) return;
        Ascension.WarAtlas.Close();
        ModContent.GetInstance<ManualSystem>()?.Close();
        LegionDebugApi.CloseUi();
        _ui.SetState(new ThreeFrontsDebugPanel(() => _ui.SetState(null), ThreeFrontsDebugPanel.WrathTabIndex));
        Mod.Logger.Info("Debug panel opened on Emperor's Wrath tab");
    }

    internal void OpenChapters()
    {
        if (Main.netMode != NetmodeID.SinglePlayer || Main.LocalPlayer.dead || Main.LocalPlayer.ghost) return;
        Ascension.WarAtlas.Close();
        ModContent.GetInstance<ManualSystem>()?.Close();
        LegionDebugApi.CloseUi();
        _ui.SetState(new ThreeFrontsDebugPanel(() => _ui.SetState(null), ThreeFrontsDebugPanel.ChaptersTabIndex));
        Mod.Logger.Info("Debug panel opened on Three Fronts chapters tab");
    }

    internal bool TimeLocked { get; private set; }

    internal void ToggleTimeLock()
    {
        if (TimeLocked)
            On_Main.UpdateTimeRate -= FreezeClock;
        else
        {
            Chapters.ChapterWorld.World.MakePractice(Main.LocalPlayer);
            On_Main.UpdateTimeRate += FreezeClock;
        }
        TimeLocked = !TimeLocked;
    }

    private static void FreezeClock(On_Main.orig_UpdateTimeRate orig)
    {
        // Keep tile and event rates intact, including changes from other mods.
        orig();
        if (!Main.gameMenu && Main.netMode == NetmodeID.SinglePlayer)
            Main.dayRate = 0;
    }

    public override void OnWorldUnload()
    {
        if (TimeLocked) ToggleTimeLock();
        _ui?.SetState(null);
    }

    public override void UpdateUI(GameTime gameTime)
    {
        if (Main.gameMenu) return;
        if (Main.netMode != NetmodeID.SinglePlayer) return;

        if (DebugHotReload.Consume())
        {
            if (_ui.CurrentState is ThreeFrontsDebugPanel current)
                _ui.SetState(new ThreeFrontsDebugPanel(() => _ui.SetState(null), current.CurrentTab));
            else if (_ui.CurrentState is DebugPanel legacy)
                _ui.SetState(new ThreeFrontsDebugPanel(() => _ui.SetState(null), legacy.CurrentTab));
            Mod.Logger.Info("40K hot reload applied");
            Main.NewText("[40K] Hot Reload", Color.LightGreen);
        }

        // Sample unified safe binding state so clean launch uses O, rebinds/clears are respected,
        // and one press cannot open and immediately close the panel.
        const string key = nameof(Warhammer40kMod) + "/DebugPanel";
        bool down = KeyLabels.IsDown(key, Keys.O);
        bool pressed = down && !_held;
        _held = down;
        if (pressed && Main.hasFocus && !Main.drawingPlayerChat && !Main.editSign &&
            !Main.editChest && !Main.ingameOptionsWindow && !Main.mapFullscreen &&
            !Main.hideUI && !PlayerInput.WritingText && !Main.blockInput)
            Toggle();

        if (_ui.CurrentState == null) return;
        if (!Main.drawingPlayerChat && Main.keyState.IsKeyDown(Keys.Escape) && Main.oldKeyState.IsKeyUp(Keys.Escape))
        {
            Close();
            return;
        }
        if (Main.netMode != NetmodeID.SinglePlayer || Main.LocalPlayer.dead || Main.LocalPlayer.ghost ||
            Main.hideUI || Main.mapFullscreen)
        {
            _ui.SetState(null);
            return;
        }
        _time = gameTime;
        _ui.Update(gameTime);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (_ui?.CurrentState == null || _time == null) return;
        layers.Insert(FieldPage.OverlayIndex(layers), new LegacyGameInterfaceLayer(
            "Warhammer40kMod: Debug", () => {
                _ui.Draw(Main.spriteBatch, _time);
                return true;
            }, InterfaceScaleType.UI));
    }
}
