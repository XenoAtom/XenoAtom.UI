// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Controls;

/// <summary>A list of commands that opens at a visual or at the pointer, and closes when the user has chosen one.</summary>
/// <remarks>
/// <code>
/// var menu = new Menu(
///     new MenuItem(open),
///     new MenuItem("Open recent", new ForEach&lt;string, string&gt;(files, static file => file, file => new MenuItem(file.Value, () => Open(file.Value)))),
///     new MenuSeparator(),
///     new MenuItem("Quit", app.Shutdown));
/// button.Click(() => menu.Open(button));
/// list.ContextMenu(menu);
/// </code>
/// <para>
/// While it is open, it has the keyboard: the arrows go through its items, Enter uses one, a letter finds one, and Escape closes the innermost menu. No key goes to
/// what is behind it. All menus have closed when the command runs, so the keyboard is where it was before, and the command can open a dialog.
/// </para>
/// </remarks>
public sealed partial class Menu : Visual, IItemList, IHearsOutside
{
    // Long enough to cross an item on the way to another one, and short enough to feel like an answer.
    private static readonly TimeSpan s_delay = TimeSpan.FromMilliseconds(250);

    private readonly VStack _items;
    private readonly BindableList<MenuItem> _attached = [];
    private readonly Computed<bool> _hasMarks;
    private readonly TypeToFind _typed = new();
    private Layer? _layer;

    // The item that has opened this menu, and its menu. Both can have left the window when this one hears that it has closed.
    private MenuItem? _opener;
    private Menu? _outer;

    // The item whose menu is open, and the one that waits for the timer.
    private MenuItem? _opened;
    private MenuItem? _wanted;
    private UITimer? _timer;
    private PointF64? _pointer;

    // A key has opened the menu, and its items come with the next frame.
    private bool _choosesFirst;

    /// <summary>Initializes a new instance of the <see cref="Menu"/> class.</summary>
    /// <param name="items">
    /// What is in it: a <see cref="MenuItem"/> or a <see cref="MenuSeparator"/>, or an <see cref="If"/> or a <see cref="ForEach{T, TKey}"/> that makes some.
    /// </param>
    /// <exception cref="InvalidOperationException">One of them is in a visual already.</exception>
    public Menu(params ReadOnlySpan<Visual> items)
    {
        _items = new VStack(items) { MinWidth = 120, HorizontalAlignment = HorizontalAlignment.Stretch };
        _hasMarks = new Computed<bool>(() =>
        {
            foreach (var item in _attached)
            {
                if (item.HasMark)
                {
                    return true;
                }
            }

            return false;
        });
        SetOnlyChild(new FloatPlate(new ScrollViewer(_items) { LeavesKeys = true }) { Padding = new InsetsF64(4) });
    }

    /// <summary>Called when the menu has closed, whatever the reason was. The command of the chosen item runs after it.</summary>
    public event EventHandler? Closed;

    /// <summary>Gets whether it is open.</summary>
    public bool IsOpen => _layer?.IsOpen == true;

    /// <summary>Gets whether one of the items has an icon, or shows whether it is on. Then all of them leave room for it, and the texts begin at the same place.</summary>
    public bool HasMarks => _hasMarks.Value;

    /// <summary>Gets or sets what has this menu beside others, such as a <see cref="MenuBar"/>.</summary>
    internal IMenuHost? Host { get; set; }

    /// <summary>Gets the menu that was opened first, of those in which this one is.</summary>
    private Menu Outermost => _outer?.Outermost ?? this;

    /// <summary>Gets or sets the visual whose language the menu has, when it does not stand at it.</summary>
    internal Visual? WordsOf { get; set; }

    /// <inheritdoc/>
    /// <remarks>It has the keyboard while no item is chosen.</remarks>
    protected internal override bool IsFocusable => true;

    /// <summary>Adds something at the end.</summary>
    /// <param name="item">A <see cref="MenuItem"/>, a <see cref="MenuSeparator"/>, or something that makes some.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="item"/> is in a visual already.</exception>
    public void Add(Visual item) => _items.Add(item);

    /// <summary>Adds something before what is in the menu.</summary>
    internal void InsertFirst(List<Visual> items)
    {
        for (var i = 0; i < items.Count; i++)
        {
            _items.Insert(i, items[i]);
        }
    }

    /// <summary>Removes something from the menu, also while it is open.</summary>
    /// <param name="item">What <see cref="Add"/> has added.</param>
    /// <returns>Whether it was in this menu.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    public bool Remove(Visual item) => _items.Remove(item);

    /// <summary>Removes everything from the menu.</summary>
    public void Clear()
    {
        while (_items.Children is [.., var last])
        {
            _items.Remove(last);
        }
    }

    /// <summary>Opens the menu below a visual, or above it when there is more room.</summary>
    /// <param name="owner">The visual. The menu closes when it goes away, and does not open while nobody can see it. The commands get it as their <see cref="CommandContext.Source"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="owner"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The owner is not in a window, or this is not the UI thread.</exception>
    public void Open(Visual owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        Open(owner, owner, position: null);
    }

    /// <summary>Opens the menu at a place in the window, such as the one of the pointer.</summary>
    /// <param name="owner">The visual to which the place belongs. The menu goes with it, closes when it goes away, and does not open while nobody can see it.</param>
    /// <param name="position">The place in the window.</param>
    /// <exception cref="ArgumentNullException"><paramref name="owner"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The owner is not in a window, or this is not the UI thread.</exception>
    public void Open(Visual owner, PointF64 position)
    {
        ArgumentNullException.ThrowIfNull(owner);
        Open(owner, owner, position);
    }

    /// <summary>Closes the menu, and the menus that were opened from it. It does nothing when it is closed.</summary>
    /// <exception cref="InvalidOperationException">This is not the UI thread.</exception>
    public void Close() => _layer?.Close();

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.Menu;

    /// <summary>Opens the menu.</summary>
    /// <param name="owner">The visual to which it belongs.</param>
    /// <param name="anchor">The visual at which it stands.</param>
    /// <param name="position">A place in the window, or <see langword="null"/> for the one of the anchor.</param>
    internal void Open(Visual owner, Visual anchor, PointF64? position)
    {
        PointF64? inAnchor = null;
        if (position is { } point && anchor.SystemWindow is not null)
        {
            var origin = anchor.GetPositionInWindow();
            inAnchor = new PointF64(point.X - origin.X, point.Y - origin.Y);
        }

        if (Open(owner, new FloatPlace(anchor, PopupSide.Bottom, position is null ? new InsetsF64(0, 4) : default, inAnchor)))
        {
            TakeKeyboard(choosesFirst: owner.SystemWindow?.IsFocusVisible == true);
        }
    }

    /// <summary>Opens the menu below an item of its <see cref="Host"/>.</summary>
    /// <param name="item">The item.</param>
    /// <param name="choosesFirst">Whether the first item is chosen, because a key opens the menu.</param>
    internal void OpenAt(Visual item, bool choosesFirst)
    {
        if (Open(item, new FloatPlace(item, PopupSide.Bottom, new InsetsF64(0, 4))))
        {
            TakeKeyboard(choosesFirst);
        }
    }

    /// <summary>Opens a menu that is in this one.</summary>
    /// <param name="submenu">The menu.</param>
    /// <param name="takesKeyboard">Whether its first item is chosen.</param>
    internal void OpenSubmenu(Menu submenu, bool takesKeyboard)
    {
        foreach (var item in _attached)
        {
            if (ReferenceEquals(item.Submenu, submenu) && Choose(item))
            {
                OpenSubmenu(item, takesKeyboard);
                return;
            }
        }
    }

    /// <summary>Gets the visual with the items.</summary>
    internal Visual ItemsPart => _items;

    void IHearsOutside.OnPointerMovedOutside(PointF64 position) => Host?.OnPointerOutside(position);

    bool IHearsOutside.OnPressedOutside(PointF64 position, out Visual? target)
    {
        target = Host?.OnPressOutside(position);
        return Host is not null;
    }

    internal void OnItemAdded(MenuItem item)
    {
        _attached.Add(item);
        if (_choosesFirst && item.Focus())
        {
            _choosesFirst = false;
        }
    }

    internal void OnItemRemoved(MenuItem item)
    {
        _attached.Remove(item);
        if (ReferenceEquals(item, _wanted))
        {
            Forget();
        }
    }

    /// <summary>Does what an item is for: opens its menu, or closes all menus and runs its command.</summary>
    /// <returns>Whether the item could be used.</returns>
    internal bool Use(MenuItem item)
    {
        if (!item.IsEffectivelyEnabled || !IsOpen)
        {
            return false;
        }

        Forget();
        if (item.Submenu is not null)
        {
            var takesKeyboard = SystemWindow!.IsFocusVisible;
            if (Choose(item))
            {
                OpenSubmenu(item, takesKeyboard);
            }

            return true;
        }

        // The menus take what they know of the event with them.
        var outermost = Outermost;
        var owner = outermost._layer!.Parent;
        var isFromProgram = SystemWindow!.PersonActedAt is null;
        outermost.Close();
        return item.Command!.Run(outermost.Host?.LeaveMenus() ?? owner, isFromProgram);
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        // It gets the pointer for all its items, so that the user can go to another one before the button is up.
        e.IsHandled = true;
        if (e.Button == PointerButton.Left)
        {
            Forget();
            var item = FindItem(e.Source);
            if (Choose(item) && item is { Submenu: not null, IsEffectivelyEnabled: true })
            {
                OpenSubmenu(item, takesKeyboard: false);
            }
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (Find(e.Source) is { } menu && !ReferenceEquals(menu, this))
        {
            menu.OnPointerReleased(ref e);
            return;
        }

        e.IsHandled = true;
        if (e.Button == PointerButton.Left && FindItem(e.Source) is { Submenu: null } item)
        {
            Use(item);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (Find(e.Source) is { } menu && !ReferenceEquals(menu, this))
        {
            // This one has the pointer since the press, and the user has gone on into another one.
            menu.OnPointerMoved(ref e);
            return;
        }

        e.IsHandled = true;
        if (e.Kind == PointerKind.Touch)
        {
            return;
        }

        if (e.PositionInWindow == _pointer || SystemWindow!.IsPointerResting || (_pointer is null && SystemWindow.IsFocusVisible))
        {
            // The menu has come below a pointer that stays where it is, and the user may use the keyboard. Where it was is not known when another popup has
            // just closed below it. Then the first event only tells the place.
            _pointer = e.PositionInWindow;
            return;
        }

        var before = _pointer;
        _pointer = e.PositionInWindow;
        for (var outer = _outer; outer is not null; outer = outer._outer)
        {
            // The pointer has arrived.
            outer.Forget();
        }

        var item = FindItem(e.Source);
        if (_opened?.Submenu is { } submenu && !ReferenceEquals(item, _opened) && before is { } from && submenu.IsOnTheWay(from, e.PositionInWindow))
        {
            Wait(item);
            return;
        }

        Forget();
        if (Choose(item) && item is { Submenu: not null, IsEffectivelyEnabled: true } && !ReferenceEquals(item, _opened))
        {
            Wait(item);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        // What is behind the menu gets no key.
        e.IsHandled = true;
        var host = Outermost.Host;
        if (host?.OnMenuKey(e) == true)
        {
            return;
        }

        if (e.Modifiers is not (KeyModifiers.None or KeyModifiers.Shift))
        {
            // With AltGr a key writes a letter, and this comes as text.
            e.IsHandled = !TypeToFind.CanWrite(e.Modifiers, SystemWindow!);
            return;
        }

        Forget();
        var (into, back) = IsRightToLeft ? (Key.Left, Key.Right) : (Key.Right, Key.Left);
        var focused = SystemWindow!.FocusedVisual as MenuItem;
        switch (e.Key)
        {
            case Key.Down:
                Move(focused, 1);
                break;
            case Key.Up:
                Move(focused, -1);
                break;
            case Key.Home:
                Move(null, 1);
                break;
            case Key.End:
                Move(null, -1);
                break;
            case Key.Space when _typed.IsTyping(e.Time):
                e.IsHandled = false;
                break;
            case Key.Enter or Key.Space:
                if (!e.IsRepeat && focused is not null)
                {
                    Use(focused);
                }

                break;
            case Key.Escape:
                if (!e.IsRepeat)
                {
                    Close();
                }

                break;
            case var key when key == into && focused?.Submenu is not null:
                Use(focused);
                break;
            case var key when key == back && _outer is not null:
                Close();
                break;
            case var key when host is not null && (key == into || key == back):
                host.MoveToMenu(key == into ? 1 : -1);
                break;
            default:
                e.IsHandled = false;
                GoTo(_typed.OnKey(ref e, SystemWindow!, this, GetIndex(focused)));
                break;
        }
    }

    /// <inheritdoc/>
    protected internal override TextInputRequest? GetTextInput() => GetTextInput(this);

    /// <inheritdoc/>
    protected internal override void OnTextInput(in TextInputEvent e)
    {
        if (IsOpen)
        {
            Forget();
            GoTo(_typed.OnText(e, this, GetIndex(SystemWindow!.FocusedVisual as MenuItem)));
        }
    }

    /// <summary>Asks for the letters by which an item is found.</summary>
    /// <param name="visual">The visual with the keyboard: an item, or the menu.</param>
    internal TextInputRequest? GetTextInput(Visual visual) => IsOpen ? _typed.GetRequest(visual) : null;

    CultureInfo IItemList.Language => UIStrings.Of(WordsOf ?? this).Language;

    int IItemList.ItemCount => ItemTree.Count<MenuItem>(_items, null).Count;

    bool IItemList.CanUse(int index) => true;

    string IItemList.GetText(int index) => ItemTree.Get<MenuItem>(_items, index)?.Text ?? "";

    /// <returns>Whether it is open at this place now.</returns>
    private bool Open(Visual owner, in FloatPlace place)
    {
        if (IsOpen)
        {
            if (ReferenceEquals(_layer!.Anchor, place.Anchor) && _layer.AnchorPoint == place.Point)
            {
                return true;
            }

            Close();
            if (IsOpen)
            {
                // Who has heard that it closes has opened it somewhere else.
                return false;
            }
        }

        try
        {
            Layer.OpenFloat(_opener is null ? FloatKind.Menu : FloatKind.Submenu, this, owner, place, isDismissedOutside: true, layer =>
            {
                _layer = layer;
                layer.Closed += _ => OnClosed();
            });
        }
        catch when (!IsOpen)
        {
            _layer = null;
            throw;
        }

        _pointer = SystemWindow?.PointerPosition;
        return IsOpen;
    }

    private void TakeKeyboard(bool choosesFirst)
    {
        if (!IsOpen)
        {
            return;
        }

        _typed.Start(SystemWindow!);
        Focus();
        if (choosesFirst && ItemTree.Get<MenuItem>(_items, 0) is { } first)
        {
            first.Focus();
        }
        else if (choosesFirst)
        {
            // What a structure makes is there with the next frame.
            _choosesFirst = true;
        }
    }

    private void OnClosed()
    {
        Forget();

        // The layer knows its window, which this must not keep.
        (_layer, _pointer, _choosesFirst) = (null, null, false);
        if (_opener is { } item)
        {
            item.IsSubmenuOpen = false;
            _outer!._opened = null;
            (_opener, _outer) = (null, null);
        }

        Closed?.Invoke(this, EventArgs.Empty);
    }

    private void OpenSubmenu(MenuItem item, bool takesKeyboard)
    {
        var submenu = item.Submenu!;
        if (!submenu.IsOpen)
        {
            _opened?.Submenu!.Close();
            if (!IsOpen || item.SystemWindow is null || _opened is not null)
            {
                // Who has heard that the other menu closes has closed this one too, or has opened the next one.
                return;
            }

            // Its first item stands beside this one.
            (_opened, item.IsSubmenuOpen, submenu._opener, submenu._outer) = (item, true, item, this);
            try
            {
                if (!submenu.Open(item, new FloatPlace(item, PopupSide.Right, new InsetsF64(4))) && ReferenceEquals(_opened, item))
                {
                    // Nobody sees the item.
                    (_opened, item.IsSubmenuOpen, submenu._opener, submenu._outer) = (null, false, null, null);
                }
            }
            catch when (!submenu.IsOpen)
            {
                (_opened, item.IsSubmenuOpen, submenu._opener, submenu._outer) = (null, false, null, null);
                throw;
            }
        }

        if (takesKeyboard)
        {
            submenu.TakeKeyboard(choosesFirst: true);
        }
    }

    /// <summary>Gives the keyboard to an item, and closes the menu of another one.</summary>
    /// <returns>Whether this menu is still the one that the user works with. Who hears that the other one closes can close this one, or open the next one.</returns>
    private bool Choose(MenuItem? item)
    {
        if (item is not null && !ReferenceEquals(item, _opened) && _opened is { Submenu: { } submenu })
        {
            submenu.Close();
            if (!IsOpen || !IsSelfOrAround(SystemWindow!.FocusedVisual))
            {
                return false;
            }
        }

        if (item?.Focus() != true && _opened is null)
        {
            Focus();
        }

        return true;
    }

    /// <summary>Chooses an item when the pointer has stayed for a moment, and opens its menu.</summary>
    private void Wait(MenuItem? item)
    {
        _wanted = item;
        _timer ??= new UITimer(s_delay, OnWaited);
        _timer.Start();
    }

    private void OnWaited()
    {
        var item = _wanted;
        _wanted = null;
        if (!IsOpen)
        {
            return;
        }

        if (Choose(item) && item is { Submenu: not null, IsEffectivelyEnabled: true })
        {
            OpenSubmenu(item, takesKeyboard: false);
        }
    }

    private void Forget()
    {
        _wanted = null;
        _timer?.Stop();
    }

    /// <summary>Finds out whether the pointer goes to this menu: it stays in the triangle between where it was and the near edge of the menu.</summary>
    private bool IsOnTheWay(PointF64 from, PointF64 to)
    {
        if (!IsOpen)
        {
            return false;
        }

        var place = new RectF64(GetPositionInWindow(), Size);
        var isAtRight = place.Left + (place.Width / 2) > from.X;
        var edge = isAtRight ? place.Left : place.Right;
        var (way, step) = isAtRight ? (edge - from.X, to.X - from.X) : (from.X - edge, from.X - to.X);
        if (step <= 0 || way <= 0)
        {
            return false;
        }

        var part = Math.Min(1, step / way);
        return to.Y >= from.Y + ((place.Top - from.Y) * part) && to.Y <= from.Y + ((place.Bottom - from.Y) * part);
    }

    /// <summary>Finds the menu in which a visual is.</summary>
    internal static Menu? Find(Visual? visual)
    {
        while (visual is not (null or Menu))
        {
            visual = visual.PlaceParent;
        }

        return visual as Menu;
    }

    private MenuItem? FindItem(Visual? visual)
    {
        for (; visual is not null; visual = visual.PlaceParent)
        {
            if (visual is MenuItem item)
            {
                return ReferenceEquals(item.ParentMenu, this) ? item : null;
            }
        }

        return null;
    }

    /// <summary>Chooses the next item that can be used. After the last one comes the first one.</summary>
    private void Move(MenuItem? from, int step)
    {
        if (ItemTree.GetNext(_items, from, step) is { } item)
        {
            ChooseWithKey(item);
        }
    }

    /// <summary>Gets the number of an item among those that can be used, or -1.</summary>
    private int GetIndex(MenuItem? item) => ItemTree.Count(_items, item).Index;

    private void GoTo(int index)
    {
        if (index >= 0 && ItemTree.Get<MenuItem>(_items, index) is { } item)
        {
            ChooseWithKey(item);
        }
    }

    private void ChooseWithKey(MenuItem item)
    {
        if (Choose(item))
        {
            item.ScrollIntoView();
        }
    }
}
