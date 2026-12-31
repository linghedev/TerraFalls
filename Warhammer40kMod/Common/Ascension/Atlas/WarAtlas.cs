using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Doctrines;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Client-side ModSystem hosting the Imperial War-Table (WarAtlas).
/// Coordinates cleanly with ManualSystem, DebugPanelSystem, Legion Codex, and vanilla modal screens.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class WarAtlas : ModSystem
{
    private static WarAtlas _instance;

    private UserInterface _ui;
    private AtlasTableState _state;
    private GameTime _lastTime;
    private bool _wasDrawingChat;
    private int _rememberedTab;
    private int _rememberedIndex;

    public static bool Visible => _instance?._ui?.CurrentState != null;

    public override void Load()
    {
        _instance = this;
        _ui = new UserInterface();
        _state = null;
        _lastTime = null;
        _wasDrawingChat = false;
        _rememberedTab = 0;
        _rememberedIndex = 0;
    }

    public override void Unload()
    {
        _ui?.SetState(null);
        _ui = null;
        _state = null;
        _lastTime = null;
        _wasDrawingChat = false;
        _rememberedTab = 0;
        _rememberedIndex = 0;
        if (ReferenceEquals(_instance, this))
            _instance = null;
    }

    public override void OnWorldUnload()
    {
        _wasDrawingChat = false;
        _rememberedTab = 0;
        _rememberedIndex = 0;
        CloseInternal(playSound: false);
    }

    public static void Open(int tab = 0, int index = 0)
    {
        if (Main.dedServ)
            return;
        _instance?.OpenInternal(tab, index);
    }

    public static void Toggle()
    {
        if (Main.dedServ || _instance == null)
            return;

        if (Visible)
            _instance.CloseInternal(playSound: true);
        else
            _instance.OpenInternal(_instance._rememberedTab, _instance._rememberedIndex);
    }

    public static void Close()
    {
        if (Main.dedServ)
            return;
        _instance?.CloseInternal(playSound: true);
    }

    private void OpenInternal(int tab, int index)
    {
        if (_ui == null || Main.gameMenu || Main.hideUI || Main.mapFullscreen
            || Main.ingameOptionsWindow || Main.inFancyUI
            || Main.editSign || Main.editChest || Main.hairWindow || Main.clothesWindow)
            return;

        Player player = Main.LocalPlayer;
        if (player is not { active: true, dead: false, ghost: false })
            return;

        // Close competing mod screens cleanly
        ApothecaryHudSystem.ClosePanel();
        ModContent.GetInstance<ManualSystem>()?.Close();
        ModContent.GetInstance<DebugPanelSystem>()?.Close();
        LegionDebugApi.CloseUi();

        // Dismiss conflicting vanilla modal screens so War-Table never stacks over inventory/chests/NPC dialogs
        if (Main.playerInventory) Main.playerInventory = false;
        if (player.talkNPC >= 0) player.SetTalkNPC(-1);
        if (player.sign >= 0) player.sign = -1;
        if (player.chest != -1) player.chest = -1;

        int safeTabs = Math.Max(1, AtlasIndex.Tabs);
        int clampedTab = Math.Clamp(tab, 0, safeTabs - 1);
        int count = Math.Max(0, AtlasIndex.Count(clampedTab));
        int clampedIndex = count > 0 ? Math.Clamp(index, 0, count - 1) : 0;

        bool wasOpen = _ui.CurrentState != null;
        if (_state == null)
            _state = new AtlasTableState(clampedTab, clampedIndex);
        else
            _state.Navigate(clampedTab, clampedIndex, resetFilter: true);

        _rememberedTab = clampedTab;
        _rememberedIndex = clampedIndex;

        if (!wasOpen)
        {
            _ui.SetState(_state);
            SoundEngine.PlaySound(SoundID.MenuOpen with { Volume = 0.55f });
        }
        else
        {
            SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.45f });
        }
    }

    private void CloseInternal(bool playSound)
    {
        if (_ui?.CurrentState == null)
            return;

        if (_state != null)
        {
            _rememberedTab = _state.CurrentTab;
            _rememberedIndex = _state.CurrentIndex;
        }

        _ui.SetState(null);
        if (playSound && !Main.gameMenu)
            SoundEngine.PlaySound(SoundID.MenuClose with { Volume = 0.45f });
    }

    private static bool HasConflictingModalUi(Player player)
    {
        if (Main.gameMenu || Main.hideUI || Main.mapFullscreen
            || Main.ingameOptionsWindow || Main.inFancyUI
            || Main.playerInventory || Main.editSign || Main.editChest
            || Main.hairWindow || Main.clothesWindow)
            return true;

        if (player is not { active: true, dead: false, ghost: false })
            return true;

        if (player.talkNPC >= 0 || player.sign >= 0 || player.chest != -1)
            return true;

        if (ModContent.GetInstance<ManualSystem>()?.Open == true) return true;
        if (ModContent.GetInstance<DebugPanelSystem>()?.Open == true) return true;
        if (LegionDebugApi.IsUiOpen || ApothecaryHudSystem.PanelOpen) return true;
        return false;
    }

    public override void UpdateUI(GameTime gameTime)
    {
        _lastTime = gameTime;
        if (_ui?.CurrentState == null)
        {
            _wasDrawingChat = Main.drawingPlayerChat;
            return;
        }

        Player player = Main.LocalPlayer;
        bool escPressed = !Main.drawingPlayerChat && !_wasDrawingChat
            && Main.keyState.IsKeyDown(Keys.Escape) && Main.oldKeyState.IsKeyUp(Keys.Escape);
        _wasDrawingChat = Main.drawingPlayerChat;

        if (HasConflictingModalUi(player) || escPressed)
        {
            CloseInternal(playSound: escPressed);
            return;
        }

        _ui.Update(gameTime);

        if (_state != null)
        {
            _rememberedTab = _state.CurrentTab;
            _rememberedIndex = _state.CurrentIndex;
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (_ui?.CurrentState == null || _lastTime == null || HasConflictingModalUi(Main.LocalPlayer))
            return;

        layers.Insert(FieldPage.OverlayIndex(layers), new LegacyGameInterfaceLayer(
            "Warhammer40kMod: War Atlas",
            () =>
            {
                _ui.Draw(Main.spriteBatch, _lastTime);
                return true;
            },
            InterfaceScaleType.UI));
    }
}
