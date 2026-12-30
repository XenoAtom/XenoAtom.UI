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
public sealed partial class Menu : Visual
{
    // Long enough to cross an item on the way to another one, and short enough to feel like an answer.
    private static readonly TimeSpan s_delay = TimeSpan.FromMilliseconds(250);

    private readonly VStack _items;
    private readonly BindableList<MenuItem> _attached = [];
    private readonly Computed<bool> _hasMarks;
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
        SetOnlyChild(new FloatPlate(new ScrollViewer(_items)) { Padding = new InsetsF64(4) });
    }

    /// <summary>Called when the menu has closed, whatever the reason was. The command of the chosen item runs after it.</summary>
    public event EventHandler? Closed;

    /// <summary>Gets whether it is open.</summary>
    public bool IsOpen => _layer?.IsOpen == true;

    /// <summary>Gets whether one of the items has an icon, or shows whether it is on. Then all of them leave room for it, and the texts begin at the same place.</summary>
    public bool HasMarks => _hasMarks.Value;

    /// <inheritdoc/>
    /// <remarks>It has the keyboard while no item is chosen.</remarks>
    protected internal override bool IsFocusable => true;

    /// <summary>Adds something at the end.</summary>
    /// <param name="item">A <see cref="MenuItem"/>, a <see cref="MenuSeparator"/>, or something that makes some.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="item"/> is in a visual already.</exception>
    public void Add(Visual item) => _items.Add(item);

    /// <summary>Opens the menu below a visual, or above it when there is more room.</summary>
    /// <param name="owner">The visual. The menu closes when it goes away. The commands get it as their <see cref="CommandContext.Source"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="owner"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The owner is not in a window, or this is not the UI thread.</exception>
    public void Open(Visual owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        Open(owner, owner, position: null);
    }

    /// <summary>Opens the menu at a place in the window, such as the one of the pointer.</summary>
    /// <param name="owner">The visual to which the place belongs. The menu goes with it, and closes when it goes away.</param>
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
        if (position is { } point && anchor.Window is not null)
        {
            var origin = anchor.GetPositionInWindow();
            inAnchor = new PointF64(point.X - origin.X, point.Y - origin.Y);
        }

        Open(owner, new FloatPlace(anchor, PopupSide.Bottom, position is null ? new InsetsF64(0, 4) : default, inAnchor));
        TakeKeyboard(choosesFirst: owner.Window?.IsFocusVisible == true);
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
            var takesKeyboard = Window!.IsFocusVisible;
            Choose(item);
            OpenSubmenu(item, takesKeyboard);
            return true;
        }

        var outermost = this;
        while (outermost._outer is { } outer)
        {
            outermost = outer;
        }

        // The menus take what they know of the event with them.
        var owner = outermost._layer!.Parent;
        var isFromProgram = Window!.PersonActedAt is null;
        outermost.Close();
        return item.Command!.Run(owner, isFromProgram);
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
            Choose(item);
            if (item is { Submenu: not null, IsEffectivelyEnabled: true })
            {
                OpenSubmenu(item, takesKeyboard: false);
            }
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        e.IsHandled = true;
        if (e.Button == PointerButton.Left && FindItem(e.Source) is { Submenu: null } item)
        {
            Use(item);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        e.IsHandled = true;
        if (e.Position == _pointer || e.Kind == PointerKind.Touch)
        {
            // The menu has opened below a pointer that stays where it is. The user may use the keyboard.
            return;
        }

        var before = _pointer;
        _pointer = e.Position;
        for (var outer = _outer; outer is not null; outer = outer._outer)
        {
            // The pointer has arrived.
            outer.Forget();
        }

        var item = FindItem(e.Source);
        if (_opened?.Submenu is { } submenu && !ReferenceEquals(item, _opened) && before is { } from && submenu.IsOnTheWay(from, e.Position))
        {
            Wait(item);
            return;
        }

        Forget();
        Choose(item);
        if (item is { Submenu: not null, IsEffectivelyEnabled: true } && !ReferenceEquals(item, _opened))
        {
            Wait(item);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        // What is behind the menu gets no key.
        e.IsHandled = true;
        if (e.Modifiers is not (KeyModifiers.None or KeyModifiers.Shift))
        {
            return;
        }

        Forget();
        var (into, back) = IsRightToLeft ? (Key.Left, Key.Right) : (Key.Right, Key.Left);
        var focused = Window!.FocusedVisual as MenuItem;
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
            case Key.Enter or Key.Space when !e.IsRepeat && focused is not null:
                Use(focused);
                break;
            case Key.Escape:
                Close();
                break;
            case var key when key == into && focused?.Submenu is not null:
                Use(focused);
                break;
            case var key when key == back && _outer is not null:
                Close();
                break;
            case >= Key.A and <= Key.Z:
                Find(focused, (char)('A' + (e.Key - Key.A)));
                break;
            case >= Key.D0 and <= Key.D9:
                Find(focused, (char)('0' + (e.Key - Key.D0)));
                break;
        }
    }

    private void Open(Visual owner, in FloatPlace place)
    {
        if (IsOpen)
        {
            if (ReferenceEquals(_layer!.Anchor, place.Anchor) && _layer.AnchorPoint == place.Point)
            {
                return;
            }

            Close();
            if (IsOpen)
            {
                // Who has heard that it closes has opened it somewhere else.
                return;
            }
        }

        Layer.OpenFloat(_opener is null ? FloatKind.Menu : FloatKind.Submenu, this, owner, place, isDismissedOutside: true, layer =>
        {
            _layer = layer;
            layer.Closed += _ => OnClosed();
        });
        _pointer = Window?.PointerPosition;
    }

    private void TakeKeyboard(bool choosesFirst)
    {
        if (!IsOpen)
        {
            return;
        }

        Focus();
        if (choosesFirst && FindItem(0) is { } first)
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
            if (!IsOpen || item.Window is null || _opened is not null)
            {
                // Who has heard that the other menu closes has closed this one too, or has opened the next one.
                return;
            }

            // Its first item stands beside this one.
            (_opened, item.IsSubmenuOpen, submenu._opener, submenu._outer) = (item, true, item, this);
            try
            {
                submenu.Open(item, new FloatPlace(item, PopupSide.Right, new InsetsF64(4)));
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
    private void Choose(MenuItem? item)
    {
        if (item is not null && !ReferenceEquals(item, _opened))
        {
            _opened?.Submenu!.Close();
        }

        if (item?.Focus() != true && _opened is null)
        {
            Focus();
        }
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

        Choose(item);
        if (item is { Submenu: not null, IsEffectivelyEnabled: true })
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

    private MenuItem? FindItem(Visual? visual)
    {
        for (; visual is not null; visual = visual.PlaceParent)
        {
            if (visual is MenuItem item)
            {
                return ReferenceEquals(item.Menu, this) ? item : null;
            }
        }

        return null;
    }

    /// <summary>Chooses the next item that can be used. After the last one comes the first one.</summary>
    private void Move(MenuItem? from, int step)
    {
        var (count, index) = CountItems(from);
        index = index >= 0 ? index + step : step > 0 ? 0 : count - 1;
        if (count > 0 && FindItem((index + count) % count) is { } item)
        {
            ChooseWithKey(item);
        }
    }

    /// <summary>Chooses the next item that begins with a letter.</summary>
    private void Find(MenuItem? from, char letter)
    {
        var (count, index) = CountItems(from);
        for (var i = 1; i <= count; i++)
        {
            var item = FindItem((index + i) % count)!;
            if (CultureInfo.CurrentCulture.CompareInfo.IsPrefix(item.Text, [letter], CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace))
            {
                ChooseWithKey(item);
                return;
            }
        }
    }

    private void ChooseWithKey(MenuItem item)
    {
        Choose(item);
        item.ScrollIntoView();
    }

    /// <summary>Counts the items that can be used.</summary>
    /// <returns>How many there are, and which one of them an item is, or -1.</returns>
    private (int Count, int Index) CountItems(MenuItem? item)
    {
        var (count, index) = (0, -1);
        Count(_items);
        return (count, index);

        void Count(Visual visual)
        {
            foreach (var child in visual.UntrackedChildren)
            {
                if (child is not MenuItem own)
                {
                    Count(child);
                }
                else if (CanBeUsed(own))
                {
                    index = ReferenceEquals(own, item) ? count : index;
                    count++;
                }
            }
        }
    }

    /// <summary>Finds one of the items that can be used, by its number.</summary>
    private MenuItem? FindItem(int index)
    {
        return Find(_items, ref index);

        static MenuItem? Find(Visual visual, ref int index)
        {
            foreach (var child in visual.UntrackedChildren)
            {
                if (child is not MenuItem item)
                {
                    if (Find(child, ref index) is { } found)
                    {
                        return found;
                    }
                }
                else if (CanBeUsed(item) && index-- == 0)
                {
                    return item;
                }
            }

            return null;
        }
    }

    private static bool CanBeUsed(MenuItem item) => item is { IsEffectivelyEnabled: true, IsEffectivelyVisible: true, IsLeaving: false };
}
