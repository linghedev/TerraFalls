using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using Warhammer40kMod.Common.Graphics;
using Warhammer40kMod.Common.UI;

namespace Warhammer40kMod.Common.Ascension;

/// <summary>
/// Responsive Gothic Imperial War-Table UI state backed by AtlasIndex.
/// Designed for 800x600@100%, 1280x720@100%/125%, 1920x1080@125% (min logical width 620).
/// Efficiently evaluates only the active AtlasCard and visible paged rail slice.
/// </summary>
internal sealed class AtlasTableState : UIState
{
    private enum FocusZone : byte
    {
        Rail = 0,
        Actions = 1
    }

    private enum RailFilter : byte
    {
        All = 0,
        Pending = 1,
        Completed = 2
    }

    private const int MaxTabs = 12;
    private const int MaxVisibleRows = 14;
    private const int MaxPreviewItems = 4;
    private const int MaxActions = 6;
    private const int CacheRefreshTicks = 20;

    // Navigation & selection state
    private int _tab;
    private int _selectedIndex;
    private int _page;
    private RailFilter _filter = RailFilter.All;
    private FocusZone _focus = FocusZone.Rail;
    private int _focusedAction;
    private int _openGraceTicks = 2;

    // Cached rail indices (avoids scanning all 94 records every frame)
    private readonly List<int> _filteredIndices = new(96);
    private int _cachedTab = -1;
    private RailFilter _cachedFilter = RailFilter.All;
    private int _cachedTotalCount = -1;
    private int _tabCompletedCount;
    private int _tabPendingCount;
    private ulong _nextCacheTick;
    private bool _cacheDirty = true;

    // Reusable Item pool for ItemSlot.DrawItemIcon (zero per-frame Item allocations)
    private readonly Item[] _previewItems = new Item[MaxPreviewItems];
    private readonly int[] _previewItemTypes = new int[MaxPreviewItems];
    private int _activeItemCount;

    // Active card snapshot & cached interactive action list
    private AtlasCard _currentCard;
    private readonly AtlasChoice[] _activeActions = new AtlasChoice[MaxActions];
    private int _activeActionCount;
    private ulong _cardTick;
    private int _cardTab = -1;
    private int _cardIndex = -1;
    private bool _cardDirty = true;

    // Layout geometry (recomputed cleanly when viewport or UI scale changes)
    private float _lastViewW;
    private float _lastViewH;
    private float _lastUiScale;
    private float _fontScale = 1f;
    private bool _compact;
    private int _rowsPerPage = 9;
    private int _tabCount = 7;

    private Rectangle _panelRect;
    private Rectangle _headerRect;
    private Rectangle _closeRect;
    private readonly Rectangle[] _tabRects = new Rectangle[MaxTabs];
    private Rectangle _railOuterRect;
    private Rectangle _railListRect;
    private readonly Rectangle[] _filterRects = new Rectangle[3];
    private readonly Rectangle[] _rowRects = new Rectangle[MaxVisibleRows];
    private Rectangle _prevPageRect;
    private Rectangle _nextPageRect;
    private Rectangle _pageInfoRect;
    private int _columnX;
    private int _columnY;
    private int _columnH;
    private Rectangle _dossierRect;
    private Rectangle _footerRect;

    // Dynamic per-card sub-rects inside Dossier (updated each draw/update from active card)
    private Rectangle _crownRect;
    private Rectangle _medallionRect;
    private Rectangle _briefingRect;
    private Rectangle _objectiveRect;
    private readonly Rectangle[] _itemRects = new Rectangle[MaxPreviewItems];
    private readonly Rectangle[] _actionRects = new Rectangle[MaxActions];
    private bool _briefingTruncated;
    private bool _objectiveTruncated;

    // Input edge/repeat tracking
    private bool _clickConsumed;
    private bool _wasDrawingChat;
    private KeyboardState _prevKeys;
    private GamePadState _prevPad;
    private int _repeatTimer;
    private int _repeatDir;

    internal int CurrentTab => _tab;
    internal int CurrentIndex => _selectedIndex;

    internal AtlasTableState(int tab, int index)
    {
        for (int i = 0; i < MaxPreviewItems; i++)
        {
            _previewItems[i] = new Item();
            _previewItemTypes[i] = -1;
        }
        _prevKeys = Main.keyState;
        _prevPad = GamePad.GetState(PlayerIndex.One);
        Navigate(tab, index, resetFilter: true);
    }

    internal void Navigate(int tab, int index, bool resetFilter = false)
    {
        int tabs = Math.Max(1, AtlasIndex.Tabs);
        _tab = Math.Clamp(tab, 0, tabs - 1);
        int count = Math.Max(0, AtlasIndex.Count(_tab));
        _selectedIndex = count > 0 ? Math.Clamp(index, 0, count - 1) : 0;
        if (resetFilter)
            _filter = RailFilter.All;
        _focus = FocusZone.Rail;
        _focusedAction = 0;
        _openGraceTicks = 2;
        _cacheDirty = true;
        _cardDirty = true;
        RefreshCacheIfNeeded(Main.LocalPlayer, force: true);
        SyncPageToSelection();
    }

    internal void MarkDirty()
    {
        _cacheDirty = true;
        _cardDirty = true;
    }

    private void RefreshCacheIfNeeded(Player player, bool force = false)
    {
        int tabs = Math.Max(1, AtlasIndex.Tabs);
        _tabCount = Math.Min(tabs, MaxTabs);
        _tab = Math.Clamp(_tab, 0, tabs - 1);

        int total = Math.Max(0, AtlasIndex.Count(_tab));
        bool due = force || _cacheDirty || _cachedTab != _tab || _cachedFilter != _filter
            || _cachedTotalCount != total || Main.GameUpdateCount >= _nextCacheTick;

        if (!due)
            return;

        _cacheDirty = false;
        _cachedTab = _tab;
        _cachedFilter = _filter;
        _cachedTotalCount = total;
        _nextCacheTick = Main.GameUpdateCount + CacheRefreshTicks;

        _filteredIndices.Clear();
        _tabCompletedCount = 0;
        _tabPendingCount = 0;

        bool hasPlayer = player is { active: true };
        for (int i = 0; i < total; i++)
        {
            bool done = hasPlayer && AtlasIndex.Complete(player, _tab, i);
            if (done) _tabCompletedCount++;
            else _tabPendingCount++;

            if (_filter == RailFilter.All
                || (_filter == RailFilter.Completed && done)
                || (_filter == RailFilter.Pending && !done))
            {
                _filteredIndices.Add(i);
            }
        }

        if (total == 0)
        {
            _selectedIndex = 0;
            _page = 0;
        }
        else
        {
            _selectedIndex = Math.Clamp(_selectedIndex, 0, total - 1);
            if (_filteredIndices.Count > 0 && !_filteredIndices.Contains(_selectedIndex))
                _selectedIndex = _filteredIndices[0];
        }

        ClampPage();
    }

    private int TotalPages => Math.Max(1, (_filteredIndices.Count + _rowsPerPage - 1) / Math.Max(1, _rowsPerPage));

    private void ClampPage()
    {
        _page = Math.Clamp(_page, 0, TotalPages - 1);
    }

    private void SyncPageToSelection()
    {
        int pos = _filteredIndices.IndexOf(_selectedIndex);
        if (pos >= 0)
            _page = pos / Math.Max(1, _rowsPerPage);
        ClampPage();
    }

    private void EnsureLayout()
    {
        PagesText.GetUiViewport(out float viewW, out float viewH);
        int tabs = Math.Clamp(AtlasIndex.Tabs, 1, MaxTabs);

        if (MathF.Abs(viewW - _lastViewW) < 0.5f
            && MathF.Abs(viewH - _lastViewH) < 0.5f
            && MathF.Abs(Main.UIScale - _lastUiScale) < 0.001f
            && _tabCount == tabs
            && _panelRect.Width > 0)
        {
            return;
        }

        _lastViewW = viewW;
        _lastViewH = viewH;
        _lastUiScale = Main.UIScale;
        _tabCount = tabs;

        int maxW = Math.Max(300, (int)MathF.Floor(viewW - 8f));
        int maxH = Math.Max(220, (int)MathF.Floor(viewH - 8f));
        int panelW = viewW >= 644f ? Math.Clamp((int)MathF.Round(viewW - 24f), 620, 960) : maxW;
        int panelH = viewH >= 470f ? Math.Clamp((int)MathF.Round(viewH - 24f), 448, 646) : maxH;
        panelW = Math.Min(panelW, maxW) & ~1;
        panelH = Math.Min(panelH, maxH) & ~1;

        int px = Math.Max(4, ((int)MathF.Floor(viewW) - panelW) / 2) & ~1;
        int py = Math.Max(4, ((int)MathF.Floor(viewH) - panelH) / 2) & ~1;
        _panelRect = new Rectangle(px, py, panelW, panelH);

        _compact = panelW < 700 || panelH < 510;
        _fontScale = _compact ? 0.88f : panelW >= 880 ? 1.0f : 0.94f;

        int padX = _compact ? 10 : 14;
        int headerH = _compact ? 40 : 46;
        int tabH = _compact ? 32 : 36;
        int footerH = _compact ? 28 : 30;

        _headerRect = new Rectangle(px + padX, py + 8, panelW - padX * 2, headerH);
        int closeW = _compact ? 30 : 34;
        int closeH = _compact ? 26 : 30;
        _closeRect = new Rectangle(_headerRect.Right - closeW, _headerRect.Y + (_headerRect.Height - closeH) / 2, closeW, closeH);

        // Gothic Pointed-Arch Tabs across full inner width
        int tabsTop = _headerRect.Bottom + 4;
        int tabGap = _compact ? 2 : 4;
        int totalTabW = panelW - padX * 2;
        int eachTabW = Math.Max(40, (totalTabW - tabGap * (_tabCount - 1)) / _tabCount);
        int usedTabW = eachTabW * _tabCount + tabGap * (_tabCount - 1);
        int tabStartX = px + padX + (totalTabW - usedTabW) / 2;
        for (int i = 0; i < _tabCount; i++)
            _tabRects[i] = new Rectangle(tabStartX + i * (eachTabW + tabGap), tabsTop, eachTabW, tabH);

        // Footer tray
        _footerRect = new Rectangle(px + padX, _panelRect.Bottom - 10 - footerH, panelW - padX * 2, footerH);

        // Main Twin-Column Body between Tabs and Footer
        int bodyTop = tabsTop + tabH + 4;
        int bodyBottom = _footerRect.Y - 6;
        int bodyH = Math.Max(140, bodyBottom - bodyTop);
        int bodyW = panelW - padX * 2;

        int colW = _compact ? 8 : 10;
        int railW = _compact
            ? Math.Clamp((int)(bodyW * 0.33f), 192, 232)
            : Math.Clamp((int)(bodyW * 0.34f), 220, 304);

        _railOuterRect = new Rectangle(px + padX, bodyTop, railW, bodyH);
        _columnX = _railOuterRect.Right + (_compact ? 5 : 7);
        _columnY = bodyTop;
        _columnH = bodyH;

        int dossierX = _columnX + colW + (_compact ? 5 : 7);
        int dossierW = Math.Max(220, (_panelRect.Right - padX) - dossierX);
        _dossierRect = new Rectangle(dossierX, bodyTop, dossierW, bodyH);

        // Left Rail internal regions: Filter strip + Paged rows + Pager footer
        int filterH = _compact ? 22 : 24;
        int pagerH = _compact ? 24 : 28;
        int railInnerX = _railOuterRect.X + 6;
        int railInnerW = _railOuterRect.Width - 12;

        int filterGap = 3;
        int fW = (railInnerW - filterGap * 2) / 3;
        for (int i = 0; i < 3; i++)
            _filterRects[i] = new Rectangle(railInnerX + i * (fW + filterGap), _railOuterRect.Y + 6, fW, filterH);

        int pagerY = _railOuterRect.Bottom - 6 - pagerH;
        int navBtnW = _compact ? 30 : 34;
        _prevPageRect = new Rectangle(railInnerX, pagerY, navBtnW, pagerH);
        _nextPageRect = new Rectangle(railInnerX + railInnerW - navBtnW, pagerY, navBtnW, pagerH);
        _pageInfoRect = new Rectangle(_prevPageRect.Right + 4, pagerY, Math.Max(40, _nextPageRect.X - _prevPageRect.Right - 8), pagerH);

        int listTop = _railOuterRect.Y + 6 + filterH + 5;
        int listH = Math.Max(60, pagerY - 5 - listTop);
        _railListRect = new Rectangle(railInnerX, listTop, railInnerW, listH);

        int rowH = _compact ? 27 : 31;
        int rowGap = 2;
        _rowsPerPage = Math.Clamp((listH + rowGap) / (rowH + rowGap), 5, MaxVisibleRows);
        int actualRowH = Math.Max(22, (listH - rowGap * (_rowsPerPage - 1)) / _rowsPerPage);
        for (int i = 0; i < _rowsPerPage; i++)
            _rowRects[i] = new Rectangle(railInnerX, listTop + i * (actualRowH + rowGap), railInnerW, actualRowH);

        SyncPageToSelection();
    }

    private void SyncActiveCard(Player player, bool force = false)
    {
        int total = Math.Max(0, AtlasIndex.Count(_tab));
        if (total <= 0 || player is not { active: true })
        {
            _currentCard = null;
            _activeItemCount = 0;
            _activeActionCount = 0;
            _cardTab = _tab;
            _cardIndex = -1;
            _cardDirty = false;
            return;
        }

        int idx = Math.Clamp(_selectedIndex, 0, total - 1);
        if (!force && !_cardDirty && _cardTab == _tab && _cardIndex == idx && _cardTick == Main.GameUpdateCount)
            return;

        _cardDirty = false;
        _cardTab = _tab;
        _cardIndex = idx;
        _cardTick = Main.GameUpdateCount;

        _currentCard = AtlasIndex.Card(player, _tab, idx);
        _activeItemCount = 0;
        _activeActionCount = 0;
        if (_currentCard == null)
            return;

        // Collect up to 4 valid ModItem/Item IDs into our reusable preview pool
        if (_currentCard.Items is { Length: > 0 } items)
        {
            for (int i = 0; i < items.Length && _activeItemCount < MaxPreviewItems; i++)
            {
                int type = items[i];
                if (type <= 0 || type >= ItemLoader.ItemCount)
                    continue;

                int slot = _activeItemCount++;
                if (_previewItemTypes[slot] != type)
                {
                    _previewItems[slot].SetDefaults(type);
                    _previewItemTypes[slot] = type;
                }
            }
        }

        // Collect up to 6 non-null actions
        if (_currentCard.Actions is { Length: > 0 } actions)
        {
            for (int i = 0; i < actions.Length && _activeActionCount < MaxActions; i++)
            {
                if (actions[i] != null)
                    _activeActions[_activeActionCount++] = actions[i];
            }
        }

        if (_activeActionCount == 0)
        {
            _focus = FocusZone.Rail;
            _focusedAction = 0;
        }
        else
        {
            _focusedAction = Math.Clamp(_focusedAction, 0, _activeActionCount - 1);
        }

        ComputeDossierSubLayout();
    }

    private void ComputeDossierSubLayout()
    {
        int pad = _compact ? 8 : 12;
        int x = _dossierRect.X + pad;
        int w = Math.Max(120, _dossierRect.Width - pad * 2);
        int top = _dossierRect.Y + pad;
        int bottom = _dossierRect.Bottom - pad;

        // 1. Crown (Medallion + Kicker + Title + Completion Stamp)
        int crownH = _compact ? 54 : 64;
        _crownRect = new Rectangle(x, top, w, crownH);
        int medSize = _compact ? 48 : 56;
        _medallionRect = new Rectangle(x, top + (crownH - medSize) / 2, medSize, medSize);

        // 2. Reserve Action Console from bottom up
        int actionBottom = bottom;
        int actionAreaTop = actionBottom;
        if (_activeActionCount > 0)
        {
            int cols = ComputeActionColumns(_activeActionCount, w);
            int rows = (_activeActionCount + cols - 1) / cols;
            int gapX = _compact ? 5 : 7;
            int gapY = _compact ? 4 : 6;
            int btnH = rows >= 3 ? (_compact ? 26 : 30) : rows == 2 ? (_compact ? 30 : 34) : (_compact ? 34 : 38);
            int totalActionH = rows * btnH + (rows - 1) * gapY;
            actionAreaTop = actionBottom - totalActionH;

            for (int i = 0; i < _activeActionCount; i++)
            {
                int row = i / cols;
                int col = i % cols;
                int itemsInRow = Math.Min(cols, _activeActionCount - row * cols);
                int btnW = (w - gapX * (itemsInRow - 1)) / itemsInRow;
                int bx = x + col * (btnW + gapX);
                int by = actionAreaTop + row * (btnH + gapY);
                // Stretch last button by 1-2px remainder so right edge aligns crisply
                if (col == itemsInRow - 1)
                    btnW = (x + w) - bx;
                _actionRects[i] = new Rectangle(bx, by, btnW, btnH);
            }
        }

        // 3. Reserve Relic Armory Pedestals directly above Actions (only if card has valid items)
        int contentBottom = _activeActionCount > 0 ? actionAreaTop - (_compact ? 6 : 8) : bottom;
        if (_activeItemCount > 0)
        {
            int trayH = _compact ? 54 : 66;
            int trayY = contentBottom - trayH;
            int gap = _compact ? 5 : 8;
            int pedW = (w - gap * (_activeItemCount - 1)) / _activeItemCount;
            for (int i = 0; i < _activeItemCount; i++)
            {
                int px = x + i * (pedW + gap);
                int pw = i == _activeItemCount - 1 ? (x + w) - px : pedW;
                _itemRects[i] = new Rectangle(px, trayY, pw, trayH);
            }
            contentBottom = trayY - (_compact ? 6 : 8);
        }

        // 4. Split remaining middle space between Briefing (Description) & Objective Strip
        int midTop = _crownRect.Bottom + (_compact ? 6 : 8);
        int midAvail = Math.Max(84, contentBottom - midTop);
        int midGap = _compact ? 5 : 7;

        int objH = Math.Clamp((int)MathF.Round((midAvail - midGap) * 0.44f), _compact ? 48 : 56, 118);
        int briefH = Math.Max(44, midAvail - midGap - objH);

        _briefingRect = new Rectangle(x, midTop, w, briefH);
        _objectiveRect = new Rectangle(x, _briefingRect.Bottom + midGap, w, objH);
    }

    private static int ComputeActionColumns(int count, int availW)
    {
        if (count <= 1) return 1;
        if (count == 2) return 2;
        if (count == 3) return availW >= 370 ? 3 : 2;
        if (count == 4) return 2;
        return availW >= 410 ? 3 : 2;
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);
        EnsureLayout();

        Player player = Main.LocalPlayer;
        RefreshCacheIfNeeded(player);
        SyncActiveCard(player);

        if (_openGraceTicks > 0)
            _openGraceTicks--;

        // Let player chat own input cleanly while open (and guard 1 frame after Enter closes chat)
        if (Main.drawingPlayerChat)
        {
            _wasDrawingChat = true;
            _clickConsumed = false;
            _prevKeys = Main.keyState;
            _prevPad = GamePad.GetState(PlayerIndex.One);
            return;
        }

        bool justClosedChat = _wasDrawingChat;
        _wasDrawingChat = false;

        Point mouse = Main.MouseScreen.ToPoint();
        bool overPanel = _panelRect.Contains(mouse);
        if (overPanel)
        {
            // Block clicks & scroll behind the War-Table while allowing full gameplay away from it
            player.mouseInterface = true;
            PlayerInput.LockVanillaMouseScroll("Warhammer40kMod: War Atlas");

            int wheel = PlayerInput.ScrollWheelDeltaForUI;
            if (wheel != 0)
                HandleScrollWheel(wheel > 0 ? -1 : 1);

            if (Main.mouseRight && Main.mouseRightRelease)
                Main.mouseRightRelease = false;
        }

        if (_openGraceTicks <= 0 && !justClosedChat)
        {
            if (Main.mouseLeft && Main.mouseLeftRelease && !_clickConsumed)
            {
                if (overPanel)
                    HandleLeftClick(mouse);
                _clickConsumed = true;
            }
            else if (!Main.mouseLeft)
            {
                _clickConsumed = false;
            }

            HandleKeyboardAndGamepad();
        }
        else
        {
            _prevKeys = Main.keyState;
            _prevPad = GamePad.GetState(PlayerIndex.One);
        }
    }

    private void HandleScrollWheel(int dir)
    {
        if (_filteredIndices.Count <= 1) return;

        if (TotalPages > 1)
        {
            int nextPage = Math.Clamp(_page + dir, 0, TotalPages - 1);
            if (nextPage != _page)
            {
                _page = nextPage;
                int firstIdx = _page * _rowsPerPage;
                if (firstIdx < _filteredIndices.Count)
                    _selectedIndex = _filteredIndices[firstIdx];
                SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.35f });
            }
        }
        else
        {
            StepSelection(dir);
        }
    }

    private void HandleLeftClick(Point mouse)
    {
        Main.mouseLeftRelease = false;

        if (_closeRect.Contains(mouse))
        {
            WarAtlas.Close();
            return;
        }

        // Arch Tabs
        for (int i = 0; i < _tabCount; i++)
        {
            if (_tabRects[i].Contains(mouse))
            {
                if (_tab != i)
                {
                    SelectTab(i);
                    SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.48f });
                }
                return;
            }
        }

        // Rail Filter Pills (All / Open / Done) when tab has multiple pages or filter active
        if (_cachedTotalCount > _rowsPerPage || _filter != RailFilter.All)
        {
            for (int i = 0; i < 3; i++)
            {
                if (_filterRects[i].Contains(mouse))
                {
                    var next = (RailFilter)i;
                    if (_filter != next)
                    {
                        _filter = next;
                        _page = 0;
                        _cacheDirty = true;
                        RefreshCacheIfNeeded(Main.LocalPlayer, force: true);
                        SyncPageToSelection();
                        SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.42f });
                    }
                    return;
                }
            }
        }

        // Rail Pager Buttons
        if (TotalPages > 1)
        {
            if (_prevPageRect.Contains(mouse))
            {
                StepPage(-1);
                return;
            }
            if (_nextPageRect.Contains(mouse))
            {
                StepPage(1);
                return;
            }
        }

        // Visible Rail Rows
        int start = _page * _rowsPerPage;
        for (int r = 0; r < _rowsPerPage; r++)
        {
            int listPos = start + r;
            if (listPos >= _filteredIndices.Count) break;
            if (_rowRects[r].Contains(mouse))
            {
                int recIdx = _filteredIndices[listPos];
                _selectedIndex = recIdx;
                _focus = FocusZone.Rail;
                _focusedAction = 0;
                SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.45f });
                return;
            }
        }

        // Dossier Action Buttons
        for (int i = 0; i < _activeActionCount; i++)
        {
            if (_actionRects[i].Contains(mouse))
            {
                _focus = FocusZone.Actions;
                _focusedAction = i;
                ExecuteAction(_activeActions[i]);
                return;
            }
        }
    }

    private void HandleKeyboardAndGamepad()
    {
        KeyboardState kb = Main.keyState;
        GamePadState pad = GamePad.GetState(PlayerIndex.One);

        bool canReadKeys = Main.hasFocus && !Main.editSign && !Main.editChest
            && !PlayerInput.WritingText && !Main.blockInput && !Main.ingameOptionsWindow;

        if (!canReadKeys)
        {
            _prevKeys = kb;
            _prevPad = pad;
            _repeatDir = 0;
            _repeatTimer = 0;
            return;
        }

        bool KeyPressed(Keys k) => kb.IsKeyDown(k) && _prevKeys.IsKeyUp(k);
        bool PadPressed(Buttons b) => PlayerInput.UsingGamepad && pad.IsConnected && pad.IsButtonDown(b) && _prevPad.IsButtonUp(b);
        bool PadDown(Buttons b) => PlayerInput.UsingGamepad && pad.IsConnected && pad.IsButtonDown(b);

        // Tab switching: Tab / Shift+Tab or Gamepad LB / RB
        bool shift = kb.IsKeyDown(Keys.LeftShift) || kb.IsKeyDown(Keys.RightShift);
        if (KeyPressed(Keys.Tab))
        {
            SelectTab((_tab + (shift ? _tabCount - 1 : 1)) % _tabCount);
            SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.46f });
        }
        else if (PadPressed(Buttons.LeftShoulder))
        {
            SelectTab((_tab + _tabCount - 1) % _tabCount);
            SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.46f });
        }
        else if (PadPressed(Buttons.RightShoulder))
        {
            SelectTab((_tab + 1) % _tabCount);
            SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.46f });
        }

        // PageUp / PageDown
        if (KeyPressed(Keys.PageUp))
            StepPage(-1);
        else if (KeyPressed(Keys.PageDown))
            StepPage(1);

        // Gamepad X cycles rail filter on multi-page tabs
        if (PadPressed(Buttons.X) && (_cachedTotalCount > _rowsPerPage || _filter != RailFilter.All))
        {
            _filter = (RailFilter)(((int)_filter + 1) % 3);
            _page = 0;
            _cacheDirty = true;
            RefreshCacheIfNeeded(Main.LocalPlayer, force: true);
            SyncPageToSelection();
            SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.42f });
        }

        // Up / Down navigation with smooth key-repeat
        bool upDown = kb.IsKeyDown(Keys.Up) || PadDown(Buttons.DPadUp);
        bool downDown = kb.IsKeyDown(Keys.Down) || PadDown(Buttons.DPadDown);
        int vert = upDown && !downDown ? -1 : downDown && !upDown ? 1 : 0;

        if (vert != 0)
        {
            bool trigger = vert != _repeatDir;
            if (trigger)
            {
                _repeatDir = vert;
                _repeatTimer = 20;
            }
            else if (--_repeatTimer <= 0)
            {
                trigger = true;
                _repeatTimer = 5;
            }

            if (trigger)
            {
                if (_focus == FocusZone.Rail)
                    StepSelection(vert);
                else if (_activeActionCount > 0)
                    StepActionVertical(vert);
            }
        }
        else
        {
            _repeatDir = 0;
            _repeatTimer = 0;
        }

        // Left / Right navigation between Rail & Action Console
        bool leftPressed = KeyPressed(Keys.Left) || PadPressed(Buttons.DPadLeft);
        bool rightPressed = KeyPressed(Keys.Right) || PadPressed(Buttons.DPadRight);

        if (rightPressed)
        {
            if (_focus == FocusZone.Rail)
            {
                if (_activeActionCount > 0)
                {
                    _focus = FocusZone.Actions;
                    _focusedAction = FirstEnabledActionIndex();
                    SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.42f });
                }
                else if (TotalPages > 1)
                {
                    StepPage(1);
                }
            }
            else if (_activeActionCount > 0)
            {
                _focusedAction = (_focusedAction + 1) % _activeActionCount;
                SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.40f });
            }
        }
        else if (leftPressed)
        {
            if (_focus == FocusZone.Actions)
            {
                int cols = ComputeActionColumns(_activeActionCount, _dossierRect.Width - (_compact ? 16 : 24));
                if (_focusedAction % cols == 0)
                {
                    _focus = FocusZone.Rail;
                    SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.40f });
                }
                else
                {
                    _focusedAction = Math.Max(0, _focusedAction - 1);
                    SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.40f });
                }
            }
            else if (TotalPages > 1)
            {
                StepPage(-1);
            }
        }

        // Confirm (Enter / Gamepad A)
        if (KeyPressed(Keys.Enter) || PadPressed(Buttons.A))
        {
            if (_focus == FocusZone.Rail)
            {
                if (_activeActionCount > 0)
                {
                    _focus = FocusZone.Actions;
                    _focusedAction = FirstEnabledActionIndex();
                    SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.45f });
                }
            }
            else if (_focusedAction >= 0 && _focusedAction < _activeActionCount)
            {
                ExecuteAction(_activeActions[_focusedAction]);
            }
        }

        // Back (Gamepad B)
        if (PadPressed(Buttons.B))
        {
            if (_focus == FocusZone.Actions)
            {
                _focus = FocusZone.Rail;
                SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.40f });
            }
            else
            {
                WarAtlas.Close();
            }
        }

        _prevKeys = kb;
        _prevPad = pad;
    }

    private void SelectTab(int tab)
    {
        _tab = Math.Clamp(tab, 0, Math.Max(0, _tabCount - 1));
        _filter = RailFilter.All;
        _page = 0;
        _focus = FocusZone.Rail;
        _focusedAction = 0;
        _selectedIndex = 0;
        _cacheDirty = true;
        RefreshCacheIfNeeded(Main.LocalPlayer, force: true);
        SyncPageToSelection();
    }

    private void StepPage(int delta)
    {
        if (TotalPages <= 1) return;
        int next = (_page + delta + TotalPages) % TotalPages;
        if (next == _page) return;
        _page = next;
        int first = _page * _rowsPerPage;
        if (first < _filteredIndices.Count)
            _selectedIndex = _filteredIndices[first];
        _focus = FocusZone.Rail;
        SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.44f });
    }

    private void StepSelection(int delta)
    {
        if (_filteredIndices.Count <= 1) return;
        int pos = _filteredIndices.IndexOf(_selectedIndex);
        if (pos < 0) pos = 0;
        int nextPos = (pos + delta + _filteredIndices.Count) % _filteredIndices.Count;
        _selectedIndex = _filteredIndices[nextPos];
        _page = nextPos / Math.Max(1, _rowsPerPage);
        _focusedAction = 0;
        SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.36f });
    }

    private void StepActionVertical(int delta)
    {
        int cols = ComputeActionColumns(_activeActionCount, _dossierRect.Width - (_compact ? 16 : 24));
        int next = _focusedAction + delta * cols;
        if (next < 0) next = Math.Max(0, _activeActionCount - 1);
        else if (next >= _activeActionCount) next = 0;
        _focusedAction = next;
        SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.40f });
    }

    private int FirstEnabledActionIndex()
    {
        for (int i = 0; i < _activeActionCount; i++)
            if (_activeActions[i].Enabled) return i;
        return 0;
    }

    private void ExecuteAction(AtlasChoice choice)
    {
        if (choice == null || Main.gameMenu || Main.LocalPlayer is not { active: true, dead: false, ghost: false })
            return;

        if (!choice.Enabled)
        {
            SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.28f, Pitch = -0.35f });
            return;
        }

        SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.58f });
        Action run = choice.Run;
        bool closeFirst = choice.Close;

        if (closeFirst)
        {
            // Close before invoking so Run() can safely open another UI or navigate WarAtlas.Open(...)
            WarAtlas.Close();
            run?.Invoke();
        }
        else
        {
            run?.Invoke();
            _cacheDirty = true;
            _cardDirty = true;
            RefreshCacheIfNeeded(Main.LocalPlayer, force: true);
            SyncActiveCard(Main.LocalPlayer, force: true);
        }
    }

    protected override void DrawSelf(SpriteBatch sb)
    {
        EnsureLayout();
        Player player = Main.LocalPlayer;
        if (player is not { active: true })
            return;

        RefreshCacheIfNeeded(player);
        SyncActiveCard(player);

        Point mouse = Main.drawingPlayerChat ? new Point(-9999, -9999) : Main.MouseScreen.ToPoint();
        float pulse = BattleEffects.Reduced ? 0f : 0.5f + 0.5f * MathF.Sin(Main.GameUpdateCount * 0.06f);
        Color cardAccent = _currentCard != null ? AtlasChrome.ReadableAccent(_currentCard.Accent) : AtlasChrome.GoldBright;

        // 1. Main War-Table Gothic Frame
        AtlasChrome.DrawWarTableFrame(sb, _panelRect, cardAccent, pulse);

        // 2. Cathedral Header Bar
        DrawHeader(sb, mouse, cardAccent);

        // 3. Pointed-Arch Tab Bar (7 Tabs)
        DrawArchTabs(sb, mouse, cardAccent);

        // Horizontal seam directly under tabs, bridged cleanly by active tab
        int seamY = _tabRects[0].Bottom;
        AtlasChrome.Fill(sb, _panelRect.X + 8, seamY, _panelRect.Width - 16, 2, AtlasChrome.GoldMid * 0.78f);
        if ((uint)_tab < (uint)_tabCount)
        {
            Rectangle activeTabRect = _tabRects[_tab];
            AtlasChrome.Fill(sb, activeTabRect.X + 4, seamY, Math.Max(4, activeTabRect.Width - 8), 2, AtlasChrome.NavyPlate);
        }

        // 4. Columned Left Index Rail + Fluted Gothic Divider Column
        DrawIndexRail(sb, player, mouse);
        AtlasChrome.DrawGothicColumn(sb, _columnX, _columnY, _columnH, _compact ? 8 : 10);

        // 5. Right Illuminated Dossier & Command Console
        int hoveredItem = -1;
        int hoveredAction = -1;
        DrawDossier(sb, mouse, cardAccent, pulse, out hoveredItem, out hoveredAction);

        // 6. Tactical War-Table Footer
        DrawFooter(sb, hoveredItem, hoveredAction);

        // 7. Floating Gothic Inspection Tooltip (drawn last so it renders above the War-Table and below Vanilla: Cursor)
        DrawActiveTooltip(sb, mouse, hoveredItem, hoveredAction);
    }

    private void DrawHeader(SpriteBatch sb, Point mouse, Color accent)
    {
        // Subtle elevated navy header backing plate
        AtlasChrome.Fill(sb, _headerRect, AtlasChrome.NavyPlate * 0.72f);
        AtlasChrome.DrawEngravedRule(sb, _headerRect.X, _headerRect.Bottom - 2, _headerRect.Width, accent);

        // Left ceremonial seal
        int sealSize = _compact ? 28 : 34;
        Rectangle sealRect = new(_headerRect.X + 6, _headerRect.Y + (_headerRect.Height - sealSize) / 2 - 1, sealSize, sealSize);
        AtlasCrests.DrawTabSeal(sb, sealRect, _tab, accent);

        // Right controls: Close button, Hotkey pill, Tab Progress Meter
        AtlasChrome.DrawUtilityButton(
            sb, _closeRect, "X", AtlasChrome.CrimsonDeep, AtlasChrome.Ivory,
            _closeRect.Contains(mouse), false, false, 0.86f * _fontScale);

        string keyBadge = $"[{AtlasKey.Label}]";
        int keyW = _compact ? 42 : 48;
        Rectangle keyRect = new(_closeRect.X - keyW - 6, _closeRect.Y, keyW, _closeRect.Height);
        AtlasChrome.DrawRecessedWell(sb, keyRect);
        AtlasChrome.DrawCenteredFitted(sb, keyBadge, keyRect, AtlasChrome.Steel, 0.72f * _fontScale, 0.48f);

        int meterW = _compact ? 114 : 154;
        Rectangle meterBox = new(keyRect.X - meterW - 8, _headerRect.Y + 4, meterW, _headerRect.Height - 10);
        string tally = _cachedTotalCount > 0
            ? AtlasText.Get("Progress", "战绩 {0}/{1}", "Cleared {0}/{1}", _tabCompletedCount, _cachedTotalCount)
            : AtlasText.Get("EmptyShort", "空卷", "Empty");
        bool allDone = _cachedTotalCount > 0 && _tabCompletedCount >= _cachedTotalCount;
        AtlasChrome.DrawSingleLine(
            sb, tally,
            new Vector2(meterBox.Right, meterBox.Y + 8),
            allDone ? AtlasChrome.Emerald : AtlasChrome.GoldText,
            meterBox.Width, 0.72f * _fontScale, 0.50f, originX: 1f);

        float ratio = _cachedTotalCount > 0 ? _tabCompletedCount / (float)_cachedTotalCount : 0f;
        AtlasChrome.DrawProgressBar(
            sb,
            new Rectangle(meterBox.X, meterBox.Bottom - 8, meterBox.Width, 8),
            ratio,
            allDone ? AtlasChrome.Emerald : AtlasChrome.GoldBright);

        // Main Title + Active Tab Sub-eyebrow
        int titleX = sealRect.Right + 10;
        int titleW = Math.Max(80, meterBox.X - titleX - 10);
        string title = AtlasText.Get("Title", "泰拉战局星图", "TERRA WAR-TABLE");
        AtlasChrome.DrawSingleLine(
            sb, title,
            new Vector2(titleX, _headerRect.Y + _headerRect.Height * 0.44f),
            AtlasChrome.GoldText, titleW, 1.04f * _fontScale, 0.66f);
    }

    private void DrawArchTabs(SpriteBatch sb, Point mouse, Color accent)
    {
        for (int i = 0; i < _tabCount; i++)
        {
            string label = AtlasIndex.Tab(i) ?? string.Empty;
            bool active = i == _tab;
            bool hovered = _tabRects[i].Contains(mouse);
            AtlasChrome.DrawArchTab(sb, _tabRects[i], label, active, hovered, false, accent, 0.76f * _fontScale);
        }
    }

    private void DrawIndexRail(SpriteBatch sb, Player player, Point mouse)
    {
        AtlasChrome.DrawRecessedWell(sb, _railOuterRect, AtlasChrome.GoldShadow, archCrown: true);

        // Filter Pills (on multi-page lists or active filter) OR clean section header
        if (_cachedTotalCount > _rowsPerPage || _filter != RailFilter.All)
        {
            string[] filterLabels =
            [
                AtlasText.Get("FilterAll", "全部 {0}", "All {0}", _cachedTotalCount),
                AtlasText.Get("FilterPending", "未竟 {0}", "Open {0}", _tabPendingCount),
                AtlasText.Get("FilterDone", "已成 {0}", "Done {0}", _tabCompletedCount)
            ];
            for (int i = 0; i < 3; i++)
            {
                bool active = (int)_filter == i;
                AtlasChrome.DrawUtilityButton(
                    sb, _filterRects[i], filterLabels[i], AtlasChrome.NavyPlate,
                    AtlasChrome.Steel, _filterRects[i].Contains(mouse), active, false, 0.66f * _fontScale);
            }
        }
        else
        {
            Rectangle headerBar = new(_railListRect.X, _railOuterRect.Y + 6, _railListRect.Width, _filterRects[0].Height);
            AtlasChrome.Fill(sb, headerBar, AtlasChrome.NavyPlate * 0.6f);
            AtlasChrome.Fill(sb, headerBar.X, headerBar.Bottom - 2, headerBar.Width, 2, AtlasChrome.GoldShadow * 0.6f);
            string tabName = AtlasIndex.Tab(_tab) ?? string.Empty;
            AtlasChrome.DrawSingleLine(
                sb, tabName,
                new Vector2(headerBar.X + 8, headerBar.Center.Y),
                AtlasChrome.GoldText, headerBar.Width - 48, 0.74f * _fontScale, 0.52f);
            AtlasChrome.DrawSingleLine(
                sb, $"{_tabCompletedCount}/{_cachedTotalCount}",
                new Vector2(headerBar.Right - 6, headerBar.Center.Y),
                _cachedTotalCount > 0 && _tabCompletedCount >= _cachedTotalCount ? AtlasChrome.Emerald : AtlasChrome.Steel,
                42, 0.68f * _fontScale, 0.50f, originX: 1f);
        }

        // Visible Paged Rows (ONLY queries Title & Complete for the visible 5..14 rows!)
        if (_filteredIndices.Count == 0)
        {
            string emptyMsg = _cachedTotalCount == 0
                ? AtlasText.Get("NoRecords", "此卷尚无记录", "No records in this archive.")
                : AtlasText.Get("NoMatches", "当前筛选无条目", "No records match filter.");
            AtlasChrome.DrawCenteredFitted(sb, emptyMsg, _railListRect, AtlasChrome.Muted, 0.74f * _fontScale, 0.52f);
        }
        else
        {
            int start = _page * _rowsPerPage;
            bool showNumbers = _cachedTotalCount > 12;

            for (int r = 0; r < _rowsPerPage; r++)
            {
                int listPos = start + r;
                if (listPos >= _filteredIndices.Count) break;

                int recIdx = _filteredIndices[listPos];
                Rectangle row = _rowRects[r];
                bool selected = recIdx == _selectedIndex;
                bool hovered = row.Contains(mouse);
                bool done = AtlasIndex.Complete(player, _tab, recIdx);

                Color fill = selected
                    ? Color.Lerp(AtlasChrome.NavyHover, AtlasChrome.GoldShadow, 0.22f)
                    : hovered ? AtlasChrome.NavyLift
                    : (r % 2 == 0 ? AtlasChrome.NavyDeep : new Color(18, 25, 42));

                AtlasChrome.Fill(sb, row, AtlasChrome.Ink);
                Rectangle inner = new(row.X + 1, row.Y + 1, row.Width - 2, row.Height - 2);
                AtlasChrome.Fill(sb, inner, fill);

                if (selected)
                {
                    Color barCol = _focus == FocusZone.Rail ? AtlasChrome.GoldBright : AtlasChrome.GoldMid;
                    AtlasChrome.Fill(sb, inner.X, inner.Y, 4, inner.Height, barCol);
                    AtlasChrome.Fill(sb, inner.X, inner.Y, inner.Width, 1, barCol * 0.65f);
                    AtlasChrome.Fill(sb, inner.X, inner.Bottom - 1, inner.Width, 1, barCol * 0.45f);
                    // Right-pointing brass indicator chevron pointing into the dossier
                    int midY = inner.Y + inner.Height / 2;
                    AtlasChrome.Fill(sb, inner.Right - 4, midY - 3, 2, 6, barCol);
                    AtlasChrome.Fill(sb, inner.Right - 2, midY - 1, 2, 2, barCol);
                }
                else if (hovered)
                {
                    AtlasChrome.Fill(sb, inner.X, inner.Y, 2, inner.Height, AtlasChrome.GoldMid * 0.8f);
                }

                // Completion / Selection status pip
                int pipX = inner.X + 8;
                int pipY = inner.Y + (inner.Height - 6) / 2;
                if (done)
                {
                    AtlasChrome.Fill(sb, pipX, pipY, 6, 6, AtlasChrome.Ink);
                    AtlasChrome.Fill(sb, pipX + 1, pipY + 1, 4, 4, AtlasChrome.Emerald);
                    AtlasChrome.Fill(sb, pipX + 2, pipY + 2, 2, 2, Color.White);
                }
                else if (selected)
                {
                    AtlasChrome.Fill(sb, pipX, pipY, 6, 6, AtlasChrome.Ink);
                    AtlasChrome.Fill(sb, pipX + 1, pipY + 1, 4, 4, AtlasChrome.GoldBright);
                }
                else
                {
                    AtlasChrome.Fill(sb, pipX + 1, pipY + 1, 4, 4, AtlasChrome.Muted * 0.65f);
                }

                int textX = pipX + 11;
                if (showNumbers)
                {
                    string numStr = (recIdx + 1).ToString("00");
                    AtlasChrome.DrawSingleLine(
                        sb, numStr,
                        new Vector2(textX, inner.Center.Y),
                        selected ? AtlasChrome.GoldMid : AtlasChrome.Muted,
                        22, 0.64f * _fontScale, 0.48f);
                    textX += _compact ? 20 : 23;
                }

                int textW = Math.Max(32, inner.Right - textX - (selected ? 9 : 6));
                string rowTitle = AtlasIndex.Title(_tab, recIdx) ?? string.Empty;
                Color titleCol = selected
                    ? AtlasChrome.GoldText
                    : done ? Color.Lerp(AtlasChrome.Ivory, AtlasChrome.Emerald, 0.25f)
                    : hovered ? Color.White : AtlasChrome.Ivory;

                AtlasChrome.DrawSingleLine(
                    sb, rowTitle,
                    new Vector2(textX, inner.Center.Y),
                    titleCol, textW, 0.74f * _fontScale, 0.50f);
            }
        }

        // Rail Pager Footer
        bool multiPage = TotalPages > 1;
        AtlasChrome.DrawUtilityButton(
            sb, _prevPageRect, "<", AtlasChrome.NavyPlate, AtlasChrome.GoldText,
            multiPage && _prevPageRect.Contains(mouse), false, !multiPage, 0.76f * _fontScale);
        AtlasChrome.DrawUtilityButton(
            sb, _nextPageRect, ">", AtlasChrome.NavyPlate, AtlasChrome.GoldText,
            multiPage && _nextPageRect.Contains(mouse), false, !multiPage, 0.76f * _fontScale);

        AtlasChrome.DrawRecessedWell(sb, _pageInfoRect);
        string pageText;
        if (_filteredIndices.Count == 0)
        {
            pageText = "0 / 0";
        }
        else if (multiPage)
        {
            int from = _page * _rowsPerPage + 1;
            int to = Math.Min(_filteredIndices.Count, (_page + 1) * _rowsPerPage);
            pageText = AtlasText.Get("PageRange", "{0}/{1} · {2}-{3}", "{0}/{1} · {2}-{3}",
                _page + 1, TotalPages, from, to);
        }
        else
        {
            int pos = Math.Max(1, _filteredIndices.IndexOf(_selectedIndex) + 1);
            pageText = $"{pos} / {_filteredIndices.Count}";
        }
        AtlasChrome.DrawCenteredFitted(sb, pageText, _pageInfoRect, AtlasChrome.Steel, 0.68f * _fontScale, 0.46f);
    }

    private void DrawDossier(
        SpriteBatch sb, Point mouse, Color accent, float pulse, out int hoveredItem, out int hoveredAction)
    {
        hoveredItem = -1;
        hoveredAction = -1;
        _briefingTruncated = false;
        _objectiveTruncated = false;

        AtlasChrome.DrawRecessedWell(sb, _dossierRect, AtlasChrome.GoldMid, archCrown: true);

        if (_currentCard == null)
        {
            string empty = AtlasText.Get("SelectPrompt", "在左侧星图目录中选择一项战报", "Select an entry from the War-Table index.");
            AtlasChrome.DrawCenteredFitted(sb, empty, _dossierRect, AtlasChrome.Muted, 0.82f * _fontScale, 0.56f);
            return;
        }

        // 1. Dossier Crown: Illuminated Medallion + Kicker + Title + Completion Stamp
        AtlasChrome.Fill(sb, _crownRect, AtlasChrome.NavyPlate * 0.58f);
        AtlasChrome.DrawEngravedRule(sb, _crownRect.X, _crownRect.Bottom - 2, _crownRect.Width, accent);

        AtlasCrests.DrawMedallion(
            sb, _medallionRect, _currentCard.Badge, _tab, _currentCard.Accent, _currentCard.Completed, pulse);

        int stampW = _compact ? 78 : 96;
        int stampH = _compact ? 22 : 24;
        Rectangle stampRect = new(_crownRect.Right - stampW - 4, _crownRect.Y + 4, stampW, stampH);
        string stampLabel = _currentCard.Completed
            ? AtlasText.Get("StatusCleared", "已达成", "CLEARED")
            : AtlasText.Get("StatusActive", "进行中", "ACTIVE");
        AtlasChrome.DrawStatusStamp(sb, stampRect, _currentCard.Completed, stampLabel, accent, 0.68f * _fontScale);

        int tx = _medallionRect.Right + (_compact ? 8 : 12);
        int kickerW = Math.Max(60, stampRect.X - tx - 8);
        string kicker = string.IsNullOrWhiteSpace(_currentCard.Kicker)
            ? (AtlasIndex.Tab(_tab) ?? string.Empty)
            : _currentCard.Kicker;
        // Tiny 4x4 accent diamond before kicker
        int ky = _crownRect.Y + (_compact ? 13 : 15);
        AtlasChrome.Fill(sb, tx, ky - 2, 4, 4, accent);
        AtlasChrome.DrawSingleLine(
            sb, kicker,
            new Vector2(tx + 9, ky),
            accent, Math.Max(40, kickerW - 9), 0.72f * _fontScale, 0.50f);

        int titleW = Math.Max(80, _crownRect.Right - tx - 6);
        string cardTitle = _currentCard.Title ?? string.Empty;
        AtlasChrome.DrawSingleLine(
            sb, cardTitle,
            new Vector2(tx, _crownRect.Y + (_compact ? 37 : 42)),
            _currentCard.Completed ? Color.Lerp(AtlasChrome.GoldText, AtlasChrome.Emerald, 0.25f) : AtlasChrome.GoldText,
            titleW, 0.98f * _fontScale, 0.62f);

        // 2. Tactical Briefing Well (Description)
        AtlasChrome.DrawRecessedWell(sb, _briefingRect, AtlasChrome.NavyLift);
        string desc = _currentCard.Description ?? string.Empty;
        int descPadX = _compact ? 9 : 12;
        int descPadY = _compact ? 6 : 8;
        float descScale = (_compact ? 0.72f : 0.76f) * _fontScale;
        float descLineH = MathF.Round(21f * descScale + 3f);
        int maxDescLines = Math.Max(2, (_briefingRect.Height - descPadY * 2) / (int)Math.Max(14f, descLineH));
        int descLines = AtlasChrome.DrawWrappedBlock(
            sb, desc,
            new Vector2(_briefingRect.X + descPadX, _briefingRect.Y + descPadY),
            AtlasChrome.Ivory,
            _briefingRect.Width - descPadX * 2,
            maxDescLines,
            descLineH,
            descScale,
            out _briefingTruncated);

        if (!_briefingTruncated)
        {
            float lastLineGlyphH = MathF.Ceiling(FontAssets.MouseText.Value.MeasureString("Ag").Y * descScale) + 2f;
            int textBottom = _briefingRect.Y + descPadY + (descLines > 0
                ? (int)MathF.Ceiling((descLines - 1) * descLineH + MathF.Max(descLineH, lastLineGlyphH))
                : 0);
            int gapY = _compact ? 6 : 8;
            int insetX = _compact ? 8 : 10;
            int vx = (_briefingRect.X + insetX) & ~1;
            int vw = ((_briefingRect.Right - insetX) - vx) & ~1;
            int vy = (textBottom + gapY + 1) & ~1;
            int vBottom = (_briefingRect.Bottom - (_compact ? 6 : 8)) & ~1;
            int vh = vBottom - vy;
            if (vw >= AtlasVignettes.MinWidth && vh >= AtlasVignettes.MinHeight)
            {
                AtlasVignettes.Draw(
                    sb,
                    new Rectangle(vx, vy, vw, vh),
                    _tab,
                    _cardIndex,
                    _currentCard.Badge,
                    accent,
                    _currentCard.Completed,
                    BattleEffects.Reduced);
            }
        }

        // 3. Live Objective / Directive Strip
        Color objAccent = _currentCard.Completed ? AtlasChrome.Emerald : accent;
        AtlasChrome.Fill(sb, _objectiveRect, AtlasChrome.Ink);
        Rectangle objInner = new(_objectiveRect.X + 2, _objectiveRect.Y + 2, _objectiveRect.Width - 4, _objectiveRect.Height - 4);
        Color objBg = _currentCard.Completed ? new Color(16, 36, 36, 245) : new Color(18, 25, 42, 248);
        AtlasChrome.Fill(sb, objInner, objBg);
        AtlasChrome.Fill(sb, objInner.X, objInner.Y, 4, objInner.Height, objAccent);
        AtlasChrome.Fill(sb, objInner.X + 4, objInner.Y, objInner.Width - 4, 2, objAccent * 0.42f);

        int objPadX = _compact ? 11 : 13;
        string objLabel = _currentCard.Completed
            ? AtlasText.Get("DirectiveMet", "战果已录", "DIRECTIVE MET")
            : AtlasText.Get("DirectiveOpen", "当前目标", "OBJECTIVE");
        AtlasChrome.DrawSingleLine(
            sb, objLabel,
            new Vector2(objInner.X + objPadX, objInner.Y + (_compact ? 9 : 11)),
            objAccent, objInner.Width - objPadX * 2, 0.66f * _fontScale, 0.48f);

        int objTextTop = objInner.Y + (_compact ? 18 : 21);
        float objScale = (_compact ? 0.70f : 0.74f) * _fontScale;
        float objLineH = MathF.Round(20f * objScale + 2f);
        int maxObjLines = Math.Max(1, (objInner.Bottom - 4 - objTextTop) / (int)Math.Max(13f, objLineH));
        AtlasChrome.DrawWrappedBlock(
            sb, _currentCard.Objective ?? string.Empty,
            new Vector2(objInner.X + objPadX, objTextTop),
            _currentCard.Completed ? Color.Lerp(AtlasChrome.Ivory, AtlasChrome.Emerald, 0.25f) : AtlasChrome.GoldText,
            objInner.Width - objPadX * 2,
            maxObjLines,
            objLineH,
            objScale,
            out _objectiveTruncated);

        // 4. Relic Armory Pedestals (0..4 items using ItemSlot.DrawItemIcon!)
        if (_activeItemCount > 0)
        {
            for (int i = 0; i < _activeItemCount; i++)
            {
                Rectangle ped = _itemRects[i];
                bool over = ped.Contains(mouse);
                if (over) hoveredItem = i;

                DrawRelicPedestal(sb, ped, _previewItems[i], accent, over, wideLayout: _activeItemCount <= 2);
            }
        }

        // 5. Command Console (0..6 Actions)
        if (_activeActionCount > 0)
        {
            int firstEnabled = FirstEnabledActionIndex();
            for (int i = 0; i < _activeActionCount; i++)
            {
                AtlasChoice choice = _activeActions[i];
                Rectangle btn = _actionRects[i];
                bool over = btn.Contains(mouse);
                if (over) hoveredAction = i;
                bool focused = _focus == FocusZone.Actions && _focusedAction == i;
                bool primary = choice.Enabled && (i == firstEnabled || choice.Close);

                AtlasChrome.DrawActionPlate(
                    sb, btn, choice.Label ?? string.Empty,
                    choice.Enabled, over, focused, primary, accent,
                    (_compact ? 0.74f : 0.80f) * _fontScale);
            }
        }
    }

    private void DrawRelicPedestal(SpriteBatch sb, Rectangle r, Item item, Color accent, bool hovered, bool wideLayout)
    {
        if (item == null || item.IsAir) return;

        Color rim = hovered ? AtlasChrome.GoldBright : AtlasChrome.GoldMid;
        AtlasChrome.Fill(sb, r, AtlasChrome.Ink);
        Rectangle inner = new(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4);
        AtlasChrome.Fill(sb, inner, hovered ? AtlasChrome.NavyLift : AtlasChrome.NavyVoid);
        AtlasChrome.Fill(sb, inner.X, inner.Y, inner.Width, 2, rim * (hovered ? 0.95f : 0.65f));
        AtlasChrome.Fill(sb, inner.X, inner.Bottom - 2, inner.Width, 2, AtlasChrome.GoldShadow * 0.6f);

        // Corner rivets
        AtlasChrome.Fill(sb, inner.X + 2, inner.Y + 2, 2, 2, rim);
        AtlasChrome.Fill(sb, inner.Right - 4, inner.Y + 2, 2, 2, rim);

        Main.instance.LoadItem(item.type);
        string itemName = Lang.GetItemNameValue(item.type);
        Color nameColor = hovered ? AtlasChrome.GoldText : AtlasChrome.RarityColor(item.rare);

        if (wideLayout && inner.Width >= 145)
        {
            // Wide vault layout: icon in left reliquary niche, item name + combat stat beside it
            int nicheSize = Math.Min(inner.Height - 8, 46);
            Rectangle niche = new(inner.X + 6, inner.Y + (inner.Height - nicheSize) / 2, nicheSize, nicheSize);
            AtlasChrome.Fill(sb, niche, AtlasChrome.Ink);
            Rectangle nicheInner = new(niche.X + 2, niche.Y + 2, niche.Width - 4, niche.Height - 4);
            AtlasChrome.Fill(sb, nicheInner, Color.Lerp(AtlasChrome.NavyDeep, accent, hovered ? 0.22f : 0.10f));

            float sizeLimit = Math.Clamp(nicheInner.Width - 6f, 22f, 34f);
            float iconScale = _compact ? 0.84f : 0.94f;
            ItemSlot.DrawItemIcon(item, ItemSlot.Context.InventoryItem, sb, nicheInner.Center.ToVector2(), iconScale, sizeLimit, Color.White);

            int tx = niche.Right + 8;
            int tw = Math.Max(32, inner.Right - tx - 6);
            AtlasChrome.DrawSingleLine(
                sb, itemName,
                new Vector2(tx, inner.Y + inner.Height * 0.34f),
                nameColor, tw, 0.74f * _fontScale, 0.50f);

            string stat = FormatItemBriefStat(item);
            if (!string.IsNullOrEmpty(stat))
            {
                AtlasChrome.DrawSingleLine(
                    sb, stat,
                    new Vector2(tx, inner.Y + inner.Height * 0.70f),
                    AtlasChrome.Steel, tw, 0.64f * _fontScale, 0.46f);
            }
        }
        else
        {
            // Compact vertical pedestal: icon centered above, fitted item name below
            int nameBand = _compact ? 16 : 18;
            int iconAreaH = Math.Max(20, inner.Height - nameBand - 4);
            Rectangle halo = new(inner.X + 4, inner.Y + 3, inner.Width - 8, iconAreaH);
            AtlasChrome.Fill(sb, halo, Color.Lerp(AtlasChrome.NavyDeep, accent, hovered ? 0.18f : 0.08f));

            float sizeLimit = Math.Clamp(Math.Min(halo.Width - 6f, halo.Height - 4f), 20f, _compact ? 26f : 32f);
            float iconScale = _compact ? 0.82f : 0.92f;
            ItemSlot.DrawItemIcon(item, ItemSlot.Context.InventoryItem, sb, halo.Center.ToVector2(), iconScale, sizeLimit, Color.White);

            Rectangle labelBox = new(inner.X + 3, inner.Bottom - nameBand - 1, inner.Width - 6, nameBand);
            AtlasChrome.DrawCenteredFitted(sb, itemName, labelBox, nameColor, 0.62f * _fontScale, 0.44f);
        }
    }

    private static string FormatItemBriefStat(Item item)
    {
        if (item == null || item.IsAir) return string.Empty;
        if (item.damage > 0)
        {
            string dmgClass = item.DamageType?.DisplayName?.Value;
            if (!string.IsNullOrWhiteSpace(dmgClass))
                return $"{item.damage} {dmgClass}";
            return AtlasText.Get("StatDamage", "{0} 伤害", "{0} DMG", item.damage);
        }
        if (item.defense > 0)
            return AtlasText.Get("StatDefense", "{0} 防御", "{0} DEF", item.defense);
        if (item.accessory)
            return AtlasText.Get("StatAccessory", "饰品", "Accessory");
        return string.Empty;
    }

    private void DrawFooter(SpriteBatch sb, int hoveredItem, int hoveredAction)
    {
        AtlasChrome.DrawRecessedWell(sb, _footerRect);

        // Right status badge (active battle alert or hotkey legend)
        bool busy = Conquest.Busy;
        string rightText = busy
            ? AtlasText.Get("BattleActive", "战局进行中", "BATTLE ACTIVE")
            : AtlasText.Get("CloseHint", "[Esc] / [{0}] 关闭", "[Esc] / [{0}] Close", AtlasKey.Label);
        Color rightCol = busy ? AtlasChrome.Amber : AtlasChrome.Muted;
        int rightW = _compact ? 112 : 148;
        AtlasChrome.DrawSingleLine(
            sb, rightText,
            new Vector2(_footerRect.Right - 10, _footerRect.Center.Y),
            rightCol, rightW, 0.66f * _fontScale, 0.48f, originX: 1f);

        // Left dynamic tactical hint (action hint takes priority, then item inspect cue, then controls legend)
        string leftText;
        Color leftCol = AtlasChrome.Steel;

        AtlasChoice inspectedChoice = hoveredAction >= 0 && hoveredAction < _activeActionCount
            ? _activeActions[hoveredAction]
            : (_focus == FocusZone.Actions && _focusedAction >= 0 && _focusedAction < _activeActionCount
                ? _activeActions[_focusedAction]
                : null);

        if (SignalsFeed.Recent(out var incoming, out var signalColor))
        {
            leftText = incoming;
            leftCol = signalColor;
        }
        else if (inspectedChoice != null && !string.IsNullOrWhiteSpace(inspectedChoice.Hint))
        {
            leftText = inspectedChoice.Enabled
                ? inspectedChoice.Hint
                : AtlasText.Get("LockedHint", "条件未满：{0}", "Locked: {0}", inspectedChoice.Hint);
            leftCol = inspectedChoice.Enabled ? AtlasChrome.GoldText : AtlasChrome.Amber;
        }
        else if (hoveredItem >= 0 && hoveredItem < _activeItemCount)
        {
            leftText = AtlasText.Get("InspectItem", "检视装备：{0}", "Inspecting: {0}",
                Lang.GetItemNameValue(_previewItems[hoveredItem].type));
            leftCol = AtlasChrome.GoldText;
        }
        else if (PlayerInput.UsingGamepad)
        {
            leftText = AtlasText.Get("GamepadLegend",
                "LB/RB 切换分页  ·  十字键选择  ·  A 确认  ·  B 返回",
                "LB/RB Tabs  ·  D-Pad Navigate  ·  A Confirm  ·  B Back");
        }
        else if (_tab == 2)
        {
            string artKey = KeyLabels.Format("Warhammer40kMod/LegionArt", "G");
            string codexKey = KeyLabels.Format("Warhammer40kMod/LegionCodex", "K");
            leftText = AtlasText.Get("FactionLegend",
                "↑↓/滚轮翻页  ·  Tab 切页  ·  Enter 执令  ·  [{0}] 战技  ·  [{1}] 典籍",
                "Arrows/Wheel Browse  ·  Tab Switch  ·  Enter Act  ·  [{0}] Art  ·  [{1}] Codex",
                artKey, codexKey);
        }
        else
        {
            leftText = AtlasText.Get("KeyboardLegend",
                "↑↓ 选择  ·  PgUp/PgDn 或滚轮翻页  ·  Tab 切换分页  ·  →/Enter 执行命令",
                "Up/Down Select  ·  PgUp/PgDn or Wheel Page  ·  Tab Switch  ·  Right/Enter Act");
        }

        int leftW = Math.Max(100, _footerRect.Width - rightW - 24);
        AtlasChrome.DrawSingleLine(
            sb, leftText,
            new Vector2(_footerRect.X + 10, _footerRect.Center.Y),
            leftCol, leftW, 0.68f * _fontScale, 0.48f);
    }

    private void DrawActiveTooltip(SpriteBatch sb, Point mouse, int hoveredItem, int hoveredAction)
    {
        if (Main.drawingPlayerChat)
            return;

        Vector2 cursor = mouse.ToVector2();

        // 1. Item Pedestal Relic Inspection Tooltip
        if (hoveredItem >= 0 && hoveredItem < _activeItemCount)
        {
            Item item = _previewItems[hoveredItem];
            if (item != null && !item.IsAir)
            {
                string name = Lang.GetItemNameValue(item.type);
                Color nameCol = AtlasChrome.RarityColor(item.rare);
                string stat = FormatItemBriefStat(item);

                var lines = new List<string>(8);
                ItemTooltip tip = Lang.GetTooltip(item.type);
                if (tip != null && tip.Lines > 0)
                {
                    int limit = Math.Min(tip.Lines, 7);
                    for (int i = 0; i < limit; i++)
                    {
                        string line = tip.GetLine(i);
                        if (!string.IsNullOrWhiteSpace(line))
                            lines.Add(line);
                    }
                }
                if (lines.Count == 0 && string.IsNullOrEmpty(stat))
                    lines.Add(AtlasText.Get("RelicPreview", "星图档案预览装备", "War-Table relic preview."));

                AtlasChrome.DrawTooltip(
                    sb, cursor, _lastViewW, _lastViewH,
                    name, nameCol, stat, AtlasChrome.Steel,
                    lines, AtlasChrome.Ivory, _fontScale);
                return;
            }
        }

        // 2. Action Choice Hint Tooltip (on hover when Hint exists)
        if (hoveredAction >= 0 && hoveredAction < _activeActionCount)
        {
            AtlasChoice c = _activeActions[hoveredAction];
            if (c != null && !string.IsNullOrWhiteSpace(c.Hint))
            {
                string sub = c.Enabled
                    ? (c.Close
                        ? AtlasText.Get("ActionDeploy", "点击执行并关闭星图", "Executes & closes War-Table")
                        : AtlasText.Get("ActionReady", "点击立即执行", "Click or press Enter to execute"))
                    : AtlasText.Get("ActionLocked", "尚未满足前置条件", "Requirement not yet met");
                Color subCol = c.Enabled ? AtlasChrome.Emerald : AtlasChrome.Amber;

                AtlasChrome.DrawTooltip(
                    sb, cursor, _lastViewW, _lastViewH,
                    c.Label ?? string.Empty, c.Enabled ? AtlasChrome.GoldText : AtlasChrome.Muted,
                    sub, subCol,
                    [c.Hint], AtlasChrome.Ivory, _fontScale);
                return;
            }
        }

        // 3. Faction Crest Medallion Tooltip (when Badge is a valid faction 0..33)
        if (_currentCard != null && _currentCard.Badge is >= 0 and < Conquest.Factions && _medallionRect.Contains(mouse))
        {
            int badge = _currentCard.Badge;
            string factionName = Conquest.Faction(badge);
            if (!string.IsNullOrWhiteSpace(factionName))
            {
                int rank = Conquest.Rank(Main.LocalPlayer, badge);
                string rankLabel = rank switch
                {
                    >= 3 => AtlasText.Get("RankCleared", "试炼阶位 III · 已授勋", "Trial Rank III · Cleared"),
                    2 => AtlasText.Get("RankTrial", "试炼阶位 II · 试炼就绪", "Trial Rank II · Trial Ready"),
                    1 => AtlasText.Get("RankAccepted", "试炼阶位 I · 已接纳", "Trial Rank I · Accepted"),
                    _ => AtlasText.Get("RankNew", "试炼阶位 0 · 尚未授勋", "Trial Rank 0 · Unpledged")
                };
                Color badgeCol = AtlasChrome.ReadableAccent(Conquest.Tint(badge));
                Color rankCol = rank >= 3 ? AtlasChrome.Emerald : rank > 0 ? AtlasChrome.GoldText : AtlasChrome.Steel;
                AtlasChrome.DrawTooltip(
                    sb, cursor, _lastViewW, _lastViewH,
                    factionName, badgeCol,
                    rankLabel, rankCol,
                    null, AtlasChrome.Ivory, _fontScale);
                return;
            }
        }

        // 4. Overflow safety net: if Briefing or Objective was truncated on a compact viewport, hover reveals full text
        if (_currentCard != null)
        {
            if (_briefingTruncated && _briefingRect.Contains(mouse) && !string.IsNullOrWhiteSpace(_currentCard.Description))
            {
                AtlasChrome.DrawTooltip(
                    sb, cursor, _lastViewW, _lastViewH,
                    _currentCard.Title ?? string.Empty, AtlasChrome.GoldText,
                    string.Empty, AtlasChrome.Steel,
                    [_currentCard.Description], AtlasChrome.Ivory, _fontScale);
            }
            else if (_objectiveTruncated && _objectiveRect.Contains(mouse) && !string.IsNullOrWhiteSpace(_currentCard.Objective))
            {
                AtlasChrome.DrawTooltip(
                    sb, cursor, _lastViewW, _lastViewH,
                    AtlasText.Get("DirectiveOpen", "当前目标", "OBJECTIVE"),
                    _currentCard.Completed ? AtlasChrome.Emerald : AtlasChrome.GoldBright,
                    string.Empty, AtlasChrome.Steel,
                    [_currentCard.Objective], AtlasChrome.GoldText, _fontScale);
            }
        }
    }
}
