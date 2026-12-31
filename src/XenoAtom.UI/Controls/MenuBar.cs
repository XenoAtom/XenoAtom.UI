// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The menus of an application beside each other, at the upper edge of a window or in its <see cref="TitleBar"/>.</summary>
/// <remarks>
/// <code>
/// new MenuBar(
///     new MenuBarItem("File", new MenuItem(open), new MenuItem(save), new MenuSeparator(), new MenuItem(quit)),
///     new MenuBarItem("View", new MenuItem(details)))
/// </code>
/// <para>
/// F10 or Alt alone gives it the keyboard, and Alt with a letter opens a menu. Then the arrows go from one menu to the next. A command runs for the visual that had the
/// keyboard before, which has it again. When the bar is too narrow, the last menus are in one at its end.
/// </para>
/// <para>
/// On macOS the menus are in the menu bar of the system while the user works with the window, and the bar itself is not there, see <see cref="UsesSystemMenu"/>.
/// </para>
/// </remarks>
public sealed partial class MenuBar : Control, IMenuHost
{
    private readonly OverflowRow _row;
    private readonly MenuBarItem _more = new();
    private readonly Computed<int[]> _letters;

    // The item whose menu is open.
    private MenuBarItem? _opened;

    // What had the keyboard before the bar.
    private Visual? _before;

    // Alt is down, and whether nothing else has happened since.
    private bool _isAltDown;
    private bool _isAltAlone;

    private SystemMenuRun? _systemMenu;

    /// <summary>Initializes a new instance of the <see cref="MenuBar"/> class.</summary>
    /// <param name="items">The menus.</param>
    /// <exception cref="ArgumentNullException">One of them is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">One of them is in a visual already.</exception>
    public MenuBar(params ReadOnlySpan<MenuBarItem> items)
    {
        AddChild(_row = new OverflowRow(_more));
        _letters = new Computed<int[]>(ChooseLetters);
        foreach (var item in items)
        {
            _row.Add(item);
        }
    }

    /// <summary>Gets the visual with the items. A renderer gives it its place and draws it.</summary>
    public Visual ItemsPart => _row;

    /// <inheritdoc/>
    internal override HorizontalAlignment AlignmentInTitle => HorizontalAlignment.Start;

    /// <summary>Gets whether it is in a <see cref="TitleBar"/>, which has a face already.</summary>
    [Bindable]
    public partial bool IsInTitleBar { get; private set; }

    /// <summary>
    /// Gets or sets whether the menus go to the menu bar of the system, where there is one, as on macOS. It is <see langword="true"/> by default. Set it to
    /// <see langword="false"/> for menus that belong to a part of a window. It counts when the bar comes into a window.
    /// </summary>
    [Bindable]
    public partial bool UsesSystemMenu { get; set; } = true;

    /// <summary>Gets whether the system shows the menus. Then the bar takes no room.</summary>
    [Bindable(Kind = PropertyKind.Visibility)]
    public partial bool IsInSystemMenu { get; private set; }

    /// <summary>Gets whether one of its menus is open.</summary>
    public bool IsOpen => _opened is not null;

    /// <summary>Gets whether the items show the letters that open them.</summary>
    [Bindable]
    internal partial bool ShowsLetters { get; private set; }

    /// <summary>Adds a menu at the end.</summary>
    /// <param name="item">The menu.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="item"/> is in a visual already.</exception>
    public void Add(MenuBarItem item) => _row.Add(item);

    /// <summary>Gets the items, also those that have no room.</summary>
    internal ReadOnlySpan<Visual> Items => _row.Items;

    private protected override bool IsEmpty => IsInSystemMenu;

    private bool HasLetters => SystemWindow?.Application is { KeyboardStyle: not KeyboardStyle.Mac };

    private bool HasKeyboard => IsOwn(SystemWindow?.FocusedVisual);

    /// <summary>Gets the place of the letter of an item in its text, or -1.</summary>
    internal int GetLetterIndex(MenuBarItem item) => _row.Items.IndexOf(item) is >= 0 and var index ? _letters.Value[index] : -1;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetMenuBar(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.MenuBar;

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        base.OnAttached();
        var window = SystemWindow!;
        for (var visual = PlaceParent; visual is not null && !IsInTitleBar; visual = visual.PlaceParent)
        {
            IsInTitleBar = visual is TitleBar;
        }

        IsInSystemMenu = UsesSystemMenu && (window.Application!.Features & PlatformFeatures.SystemMenu) != 0;
        if (IsInSystemMenu)
        {
            _systemMenu = new SystemMenuRun(this).Start();
            return;
        }

        // A control and a command come before the letters.
        window.PreviewKeyDown += OnPreviewKey;
        window.UnusedKey += OnWindowKey;
        window.KeyUp += OnWindowKeyUp;
        window.PreviewPointerPressed += OnPress;
        window.StateChanged += OnWindowChanged;
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        var window = SystemWindow!;
        _systemMenu?.End();
        _systemMenu = null;

        window.PreviewKeyDown -= OnPreviewKey;
        window.UnusedKey -= OnWindowKey;
        window.KeyUp -= OnWindowKeyUp;
        window.PreviewPointerPressed -= OnPress;
        window.StateChanged -= OnWindowChanged;
        (_before, _isAltDown, _isAltAlone, IsInTitleBar) = (null, false, false, false);
        base.OnDetached();
    }

    /// <summary>Opens the menu of an item, and closes the one of another item.</summary>
    /// <param name="item">The item.</param>
    /// <param name="isByKey">Whether a key opens it. Then its first item is chosen.</param>
    internal void Open(MenuBarItem item, bool isByKey)
    {
        if (!item.IsEffectivelyEnabled || !item.IsVisible || SystemWindow is null)
        {
            return;
        }

        var hidden = item.IsEffectivelyVisible ? null : item;
        var shown = hidden is null ? item : _more;
        if (!ReferenceEquals(shown, _opened))
        {
            CloseOpened();
            if (!CanOpen(shown))
            {
                // Who has heard that the other menu closes has opened one or a dialog, or the bar cannot be seen.
                return;
            }

            if (isByKey)
            {
                SystemWindow.ShowFocus();
            }

            if (isByKey || HasKeyboard)
            {
                TakeKeyboard(shown);
                if (!CanOpen(shown))
                {
                    // The same with who has lost the keyboard.
                    return;
                }
            }

            if (shown.IsMore)
            {
                FillMore();
            }

            (_opened, shown.IsOpen, _isAltDown) = (shown, true, false);
            UpdateLetters();
            try
            {
                shown.Menu.OpenAt(shown, isByKey && hidden is null);
            }
            finally
            {
                if (!shown.Menu.IsOpen)
                {
                    OnMenuClosed(shown);
                }
            }
        }

        if (hidden is not null && shown.Menu.IsOpen)
        {
            shown.Menu.OpenSubmenu(hidden.Menu, isByKey);
        }
    }

    private bool CanOpen(MenuBarItem item) => _opened is null && SystemWindow is { } window && ReferenceEquals(item.SystemWindow, window) && item.IsEffectivelyVisible && window.CanUse(this);

    /// <summary>Gets the item that gets the keyboard when another one has lost its place: the one for the menus without room, or the last one when all have room again.</summary>
    internal MenuBarItem? GetHeir() => _more.IsEffectivelyVisible ? _more : ItemTree.GetNext<MenuBarItem>(_row, null, -1);

    /// <summary>Runs the command of an item that the user has chosen in the menu of the system.</summary>
    internal void UseFromSystem(MenuItem item)
    {
        // Nobody goes past a dialog.
        if (SystemWindow is not { Application: { } application } window || !window.CanUse(this))
        {
            return;
        }

        // The command is for what is behind an open menu or popup, as with a press beside it.
        window.DismissLayers();

        // What the user saw can have changed meanwhile.
        if (!ReferenceEquals(item.SystemWindow, window) || !IsOffered(item) || !item.IsEffectivelyEnabled)
        {
            return;
        }

        var actedAt = window.PersonActedAt;
        window.PersonActedAt = ApplicationInfo.GetTime(application.TimeProvider);
        try
        {
            item.Command!.Run(window.FocusedVisual ?? this, isFromProgram: false);
        }
        finally
        {
            window.PersonActedAt = actedAt;
        }
    }

    /// <summary>Gets whether an item is in the menus of the system: neither it nor a menu around it is hidden, and the bar is not.</summary>
    private bool IsOffered(MenuItem item)
    {
        for (Visual? visual = item; visual is not null && !ReferenceEquals(visual, this); visual = visual.Parent)
        {
            if (!visual.IsVisible)
            {
                return false;
            }
        }

        return IsEffectivelyVisible;
    }

    /// <summary>Opens the menu with a letter.</summary>
    /// <returns>Whether there is one.</returns>
    internal bool OpenWith(char letter)
    {
        var items = _row.Items;
        var (letters, culture) = (_letters.Value, UIStrings.Of(this).Language);

        // The app can have chosen a letter twice. Then each press goes on to the next one.
        var first = SystemWindow?.FocusedVisual is { } focused ? items.IndexOf(focused) + 1 : 0;
        for (var i = 0; i < items.Length; i++)
        {
            var index = (first + i) % items.Length;
            var item = (MenuBarItem)items[index];
            if (letters[index] >= 0 && item.IsVisible && item.IsEffectivelyEnabled && char.ToUpper(item.Text[letters[index]], culture) == char.ToUpper(letter, culture))
            {
                Open(item, isByKey: true);
                return true;
            }
        }

        return false;
    }

    /// <summary>A key comes to an item while no menu is open.</summary>
    internal void OnItemKey(MenuBarItem item, ref KeyEvent e)
    {
        if (e.Modifiers != KeyModifiers.None)
        {
            return;
        }

        var (forth, back) = IsRightToLeft ? (Key.Left, Key.Right) : (Key.Right, Key.Left);
        e.IsHandled = true;
        switch (e.Key)
        {
            case var key when key == forth:
                ItemTree.GetNext(_row, item, 1)?.Focus();
                break;
            case var key when key == back:
                ItemTree.GetNext(_row, item, -1)?.Focus();
                break;
            case Key.Home:
                ItemTree.GetNext<MenuBarItem>(_row, null, 1)?.Focus();
                break;
            case Key.End:
                ItemTree.GetNext<MenuBarItem>(_row, null, -1)?.Focus();
                break;
            case Key.Down or Key.Up or Key.Enter or Key.Space:
                Open(item, isByKey: true);
                break;
            case Key.Escape:
                if (!e.IsRepeat)
                {
                    GoBack();
                }

                break;
            case >= Key.A and <= Key.Z:
                // A letter that is not Latin comes as text after its key.
                e.IsHandled = OpenWith((char)('A' + (e.Key - Key.A)));
                break;
            default:
                e.IsHandled = false;
                break;
        }
    }

    /// <summary>The menu of an item has closed, whatever the reason was.</summary>
    internal void OnMenuClosed(MenuBarItem item)
    {
        item.IsOpen = false;
        if (ReferenceEquals(item, _opened))
        {
            _opened = null;
        }
    }

    internal void UpdateLetters() => ShowsLetters = HasLetters && (_isAltDown || HasKeyboard);

    /// <summary>The pointer moves beside the open menu, so another one can open.</summary>
    internal void OnPointerOutside(PointF64 position)
    {
        if (!SystemWindow!.IsPointerResting && FindItem(position) is { } item && !ReferenceEquals(item, _opened))
        {
            Open(item, isByKey: false);
        }
    }

    void IMenuHost.OnPointerOutside(PointF64 position) => OnPointerOutside(position);

    Visual? IMenuHost.OnPressOutside(PointF64 position)
    {
        if (FindItem(position) is { } item && !ReferenceEquals(item, _opened))
        {
            return item;
        }

        CloseOpened();
        GoBack();
        return null;
    }

    bool IMenuHost.OnMenuKey(in KeyEvent e)
    {
        if (e is not { Key: Key.F10, Modifiers: KeyModifiers.None } && !(HasLetters && IsAlt(e)))
        {
            return false;
        }

        if (!e.IsRepeat)
        {
            CloseOpened();
            GoBack();
        }

        return true;
    }

    void IMenuHost.MoveToMenu(int step)
    {
        if (ItemTree.GetNext(_row, _opened, step) is { } next)
        {
            Open(next, isByKey: true);
        }
    }

    Visual? IMenuHost.LeaveMenus()
    {
        GoBack();
        return SystemWindow?.FocusedVisual;
    }

    /// <inheritdoc/>
    internal override bool ShowsChild(Visual child) => !IsInSystemMenu;

    private static bool IsAlt(in KeyEvent e) => IsAlt(e.PhysicalKey) && (e.Modifiers & ~KeyModifiers.Alt) == 0;

    // On some keyboards the right one is AltGr, which has a modifier of its own.
    private static bool IsAlt(PhysicalKey key) => key is PhysicalKey.AltLeft or PhysicalKey.AltRight;

    private bool IsOwn(Visual? visual) => visual is MenuBarItem { Bar: { } bar } && ReferenceEquals(bar, this);

    private void OnPreviewKey(object? sender, ref KeyEvent e)
    {
        if (!HasLetters)
        {
            return;
        }

        // With another key, Alt means a command, and its letters are not needed any more.
        var isAlt = IsAlt(e);
        (_isAltAlone, _isAltDown) = (isAlt && (_isAltAlone || !e.IsRepeat), isAlt);
        UpdateLetters();
    }

    private void OnWindowKey(object? sender, ref KeyEvent e)
    {
        // Another bar in the window can have used it.
        if (e.IsHandled || e.IsRepeat || !IsEffectivelyVisible || !IsEffectivelyEnabled)
        {
            return;
        }

        if (e is { Key: Key.F10, Modifiers: KeyModifiers.None })
        {
            e.IsHandled = true;
            Toggle();
        }
        else if (e.Modifiers == KeyModifiers.Alt && HasLetters && e.Key is (>= Key.A and <= Key.Z) or (>= Key.D0 and <= Key.D9))
        {
            e.IsHandled = OpenWith((char)(e.Key <= Key.Z && e.Key >= Key.A ? 'A' + (e.Key - Key.A) : '0' + (e.Key - Key.D0)));
        }
    }

    private void OnWindowKeyUp(object? sender, ref KeyEvent e)
    {
        if (!IsAlt(e.PhysicalKey))
        {
            return;
        }

        var isAlone = _isAltAlone;
        (_isAltDown, _isAltAlone) = (false, false);
        if (isAlone && !e.IsHandled && IsEffectivelyVisible && IsEffectivelyEnabled)
        {
            e.IsHandled = true;
            Toggle();
        }

        UpdateLetters();
    }

    private void OnPress(object? sender, ref PointerEvent e) => _isAltAlone = false;

    private void OnWindowChanged(object? sender, EventArgs e)
    {
        if (SystemWindow is { IsActive: false })
        {
            // The user works with another window, and comes back to the content and not to the bar.
            (_isAltDown, _isAltAlone) = (false, false);
            GoBack();
            UpdateLetters();
        }
    }

    /// <summary>Gives the keyboard to the first item, or back.</summary>
    private void Toggle()
    {
        if (HasKeyboard)
        {
            GoBack();
        }
        else if (ItemTree.GetNext<MenuBarItem>(_row, null, 1) is { } first)
        {
            SystemWindow!.ShowFocus();
            TakeKeyboard(first);
        }
    }

    private void TakeKeyboard(MenuBarItem item)
    {
        if (!HasKeyboard)
        {
            // A popup would stay open below the menus.
            SystemWindow!.DismissLayersBeside(this);
            _before = SystemWindow?.FocusedVisual;
        }

        item.Focus();
    }

    /// <summary>Gives the keyboard back when an item has it.</summary>
    private void GoBack()
    {
        var before = _before;
        _before = null;
        if (HasKeyboard && !(before is not null && SystemWindow!.SetFocus(before)))
        {
            // It has gone meanwhile, or nobody had it.
            SystemWindow!.SetFocus(null);
        }
    }

    private void CloseOpened() => _opened?.Menu.Close();

    private MenuBarItem? FindItem(PointF64 position)
    {
        foreach (var child in _row.PlacedChildren)
        {
            if (child is MenuBarItem { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } item && item.GetSeenBounds().Contains(position))
            {
                return item;
            }
        }

        return null;
    }

    /// <summary>Makes the menu with the menus that have no room.</summary>
    private void FillMore()
    {
        var menu = _more.Menu;
        menu.Clear();
        foreach (var child in _row.Items)
        {
            if (child is MenuBarItem { IsVisible: true, IsEffectivelyVisible: false } item)
            {
                // The name can change, or the menu be turned off, while the list is open.
                menu.Add(new MenuItem(() => item.Text, item.Menu).IsEnabled(() => item.IsEnabled).IsVisible(() => item.IsVisible));
            }
        }
    }

    /// <summary>Finds a letter for each item: the one that the app has chosen, or the first one that is free.</summary>
    private int[] ChooseLetters()
    {
        var items = _row.Items;
        var culture = UIStrings.Of(this).Language;
        var letters = new int[items.Length];
        letters.AsSpan().Fill(-1);
        for (var i = 0; i < items.Length; i++)
        {
            var item = (MenuBarItem)items[i];
            if (item is { IsVisible: true, Letter: { } letter })
            {
                letters[i] = IndexOf(item.Text, letter);
            }
        }

        for (var i = 0; i < items.Length; i++)
        {
            var item = (MenuBarItem)items[i];
            for (var index = 0; letters[i] < 0 && item is { IsVisible: true, Letter: null } && index < item.Text.Length; index++)
            {
                letters[i] = char.IsLetterOrDigit(item.Text[index]) && IsFree(char.ToUpper(item.Text[index], culture), items) ? index : -1;
            }
        }

        return letters;

        int IndexOf(string text, char letter)
        {
            for (var i = 0; i < text.Length; i++)
            {
                if (char.ToUpper(text[i], culture) == char.ToUpper(letter, culture))
                {
                    return i;
                }
            }

            return -1;
        }

        bool IsFree(char letter, ReadOnlySpan<Visual> items)
        {
            for (var i = 0; i < items.Length; i++)
            {
                if (letters[i] >= 0 && char.ToUpper(((MenuBarItem)items[i]).Text[letters[i]], culture) == letter)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
