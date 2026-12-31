// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.ExceptionServices;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>What is around a window in a <see cref="WindowArea"/>: its shadow, its line, and the edges at which the user changes its size. The area makes it.</summary>
/// <remarks>It is a little larger than the window, so that a hand finds the edges.</remarks>
public sealed partial class WindowBorder : Control, IWindowPlace
{
    /// <summary>How far the border reaches out of the window.</summary>
    internal const double Grip = 6;

    /// <summary>The largest <see cref="Level"/>.</summary>
    internal const int HighestLevel = 2;

    // So near to a corner, both edges move.
    private const double Corner = 14;

    // The size of a window whose app gives it none, and the one below which nobody can take it any more.
    private static readonly SizeF64 s_firstSize = new(480, 320);
    private static readonly SizeF64 s_leastSize = new(96, 40);

    // What the user holds, with the pointer or with the arrow keys.
    private Edges _held;
    private PointF64 _pointer;
    private PointF64 _press;
    private RectF64 _start;
    private RectF64 _before;
    private WindowState _stateBefore;

    // Whether a drag of what is under the pointer moves the window, see Window.IsMovedByContent.
    private bool _canMoveByContent;

    // The state of which the app has heard last, while it is another one than now.
    private WindowState? _old;

    // How a window that was put away comes back.
    private WindowState _restored;

    internal WindowBorder(WindowArea area, Window window)
    {
        (Area, ShownWindow) = (area, window);

        // An app that leaves the window out below the pointer means its edges too.
        this.IsHitTestVisible(() => ShownWindow.IsHitTestVisible);
        ContextRequested += (_, e) =>
        {
            if (e.Source is Visual { WindowPart: Hosting.WindowPart.Title })
            {
                OpenMenu(e.PositionInWindow);
                e.IsHandled = true;
            }
        };
    }

    [Flags]
    private enum Edges
    {
        None = 0,
        Left = 1,
        Top = 2,
        Right = 4,
        Bottom = 8,

        /// <summary>All of them go the same way.</summary>
        Move = 16,
    }

    /// <summary>Gets the window in it.</summary>
    public Window ShownWindow { get; }

    /// <summary>Gets the place of the window in this visual.</summary>
    public RectF64 Edge
    {
        get
        {
            var size = Size;
            return size == default ? default : new RectF64(default, size).Deflate(Round(Grip, SystemWindow?.Scale ?? 1));
        }
    }

    /// <summary>Gets whether the window has an edge: not one that fills the area, nor one with <see cref="WindowFrameKind.None"/>.</summary>
    public bool HasEdge => ShownWindow.FrameKind != WindowFrameKind.None && !IsFilling;

    /// <summary>Gets whether the user works with the window.</summary>
    public bool IsWindowActive => ShownWindow.IsActive;

    /// <summary>Gets whether the arrow keys move the window now, or change its size.</summary>
    [Bindable]
    public partial bool IsMovedByKeys { get; private set; }

    /// <summary>Gets the color that covers the window while a dialog in it waits for an answer, or <see langword="null"/>.</summary>
    [Bindable]
    public partial ThemeColor? Scrim { get; internal set; }

    internal WindowArea Area { get; }

    /// <summary>Gets a number that is larger for a window that was opened later.</summary>
    internal long Opened => ShownWindow.OpenedAt;

    /// <summary>Gets or sets a number that is larger for a window that was used later, or 0.</summary>
    internal long LastUse { get; set; }

    /// <summary>
    /// Gets or sets where the window stands when it is neither maximized nor put away, and there is room for it. It is empty before the area has a size.
    /// </summary>
    internal RectF64 Place { get; set; }

    /// <summary>Gets the border of the window to which this one belongs in the end, in the same area.</summary>
    internal WindowBorder Root => OwnerHere?.Root ?? this;

    /// <summary>
    /// Gets which windows are above others: tools of what is around the area are above its documents, and those that stay on top above all. One that belongs to another one here is never below it.
    /// </summary>
    internal int Level => ShownWindow.IsAlwaysOnTop ? HighestLevel : OwnerHere is { } owner ? owner.Level : ShownWindow is { IsTool: true, Owner: not null } ? 1 : 0;

    /// <summary>Gets whether the user has put the window away.</summary>
    internal bool IsOnShelf => (ShownWindow.ChosenState & WindowState.Hidden) != 0;

    /// <summary>Gets whether the window is not seen, because it or one to which it belongs was put away.</summary>
    internal bool IsPutAway => IsOnShelf || OwnerHere is { IsPutAway: true };

    /// <summary>Gets whether <see cref="WindowArea.Tile"/> and <see cref="WindowArea.Cascade"/> place it.</summary>
    internal bool CanTile => OwnerHere is null && ShownWindow is { CanResize: true, IsTool: false, SizeToContent: false, HasLargestSize: false };

    private WindowBorder? OwnerHere => ShownWindow.Owner?.InnerPlace is WindowBorder border && ReferenceEquals(border.Area, Area) ? border : null;

    private bool IsFilling => (ShownWindow.State & (WindowState.Maximized | WindowState.FullScreen)) != 0;

    private bool CanResize => ShownWindow is { CanResize: true, SizeToContent: false } && HasEdge;

    /// <inheritdoc/>
    Window? IWindowPlace.Around => Area.FindAround();

    /// <inheritdoc/>
    RectF64? IWindowPlace.SeenPlace => Place == default ? null : Area.ToWindow(Area.KeepIn(new RectF64(Place.TopLeft, SizeF64.Min(Place.Size, Area.Bind.Size.Peek()))));

    /// <inheritdoc/>
    internal override bool ShowsWindow => true;

    /// <inheritdoc/>
    internal override bool TakesWholePlace => true;

    /// <inheritdoc/>
    /// <remarks>So a window that moves is not drawn again, and neither is what is behind it.</remarks>
    internal override bool StartsPictures => true;

    /// <inheritdoc/>
    internal override bool IsComposable => false;

    /// <inheritdoc/>
    internal override bool HasTabStops => false;

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => CanResize;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => IsMovedByKeys;

    /// <inheritdoc/>
    internal override bool IsFocusedByPress => false;

    /// <inheritdoc/>
    /// <remarks><see cref="IsWindowActive"/> has the bit 1. The pointer over the window changes nothing.</remarks>
    protected override int FadingStates => IsWindowActive ? 1 : 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetWindowBorder(this);
    }

    /// <summary>Gets whether this window belongs to another one in the same area, also through others.</summary>
    internal bool BelongsTo(WindowBorder other)
    {
        for (var border = OwnerHere; border is not null; border = border.OwnerHere)
        {
            if (ReferenceEquals(border, other))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Takes the window with all that is in it.</summary>
    internal void Take()
    {
        // The window remembers which visual in it had the keyboard.
        _ = ShownWindow.GetInput();
        AddChild(ShownWindow);
    }

    /// <summary>Gives the window away. It stands nowhere then.</summary>
    internal void Release()
    {
        if (ReferenceEquals(ShownWindow.Parent, this))
        {
            RemoveChild(ShownWindow);
        }

        ShownWindow.LeaveArea();
    }

    internal void BringToFront() => Area.BringToFront(this);

    /// <summary>The app gives the window a place.</summary>
    internal void SetPlace(RectF64 place)
    {
        if (place != Place)
        {
            Place = place;
            Area.InvalidateArrange();
        }
    }

    /// <summary>Lets the window glide to the place that it gets now. What a hand does with it never glides, and it is where the app puts it at once.</summary>
    internal void Glide()
    {
        if (SystemWindow is not null && ControlMotions.Room is var motion && motion != Motion.None)
        {
            StartGlide().GlideOnce(motion);
        }
    }

    /// <summary>Gives the window its first place, when the area has a size already.</summary>
    internal void PlaceNow()
    {
        if (!ShownWindow.SizeToContent && Area.Bind.Size.Peek() is { Width: > 0, Height: > 0 } size)
        {
            _ = Find(size);
        }
    }

    /// <summary>Gives a window the size of its content.</summary>
    /// <param name="natural">The size of the border around it.</param>
    internal void FitTo(SizeF64 natural)
    {
        var grips = 2 * Round(Grip, SystemWindow!.Scale);
        var size = new SizeF64(Math.Max(1, natural.Width - grips), Math.Max(1, natural.Height - grips));
        if (Place == default)
        {
            Place = Area.FindPlace(this, size);
        }

        Place = new RectF64(Place.TopLeft, size);
    }

    /// <summary>Finds where the window is shown in an area of a size.</summary>
    internal RectF64 Find(SizeF64 area)
    {
        if (Place == default)
        {
            Place = Area.FindPlace(this, LimitSize(new SizeF64(Choose(ShownWindow.Width, s_firstSize.Width), Choose(ShownWindow.Height, s_firstSize.Height))));
        }

        if (IsFilling)
        {
            return new RectF64(default, area);
        }

        var size = SizeF64.Min(ShownWindow.SizeToContent ? Place.Size : ShownWindow.LimitSize(Place.Size), area);
        return Area.KeepIn(new RectF64(Place.TopLeft, size));

        static double Choose(double value, double other) => value >= 1 && double.IsFinite(value) ? value : other;
    }

    /// <summary>Gives the window its state.</summary>
    /// <param name="isActive">Whether the user works with it.</param>
    internal void ShowState(bool isActive)
    {
        // Who shows something that moves has to know that nobody sees the window around it.
        var around = (Area.SystemWindow?.State ?? 0) & (WindowState.Hidden | WindowState.Covered);
        var old = ShownWindow.ShowState((isActive ? WindowState.Active : 0) | (IsPutAway ? WindowState.Hidden : 0) | around);
        _old ??= old;
    }

    /// <summary>Tells the app when the state is another one than it knows.</summary>
    /// <returns>Whether the app has heard something. Its code can have changed everything.</returns>
    internal bool TellState()
    {
        if (_old is not { } old)
        {
            return false;
        }

        _old = null;
        if (ShownWindow.Bind.ShownState.Peek() == old)
        {
            return false;
        }

        ShownWindow.TellInnerState(old);
        return true;
    }

    /// <summary>Opens the menu of the title.</summary>
    /// <param name="position">A place in the window of the system, or <see langword="null"/> for the start of the title.</param>
    internal void OpenMenu(PointF64? position)
    {
        if (SystemWindow is null)
        {
            return;
        }

        var words = UIStrings.Of(this);
        var menu = new Menu();
        if (IsFilling)
        {
            menu.Add(new MenuItem(words.Restore, () => ShownWindow.State &= ~(WindowState.Maximized | WindowState.FullScreen)));
        }
        else
        {
            menu.Add(new MenuItem(words.MoveWindow, () => HoldWithKeys(Edges.Move)));
            if (CanResize)
            {
                menu.Add(new MenuItem(words.ResizeWindow, () => HoldWithKeys(Edges.Right | Edges.Bottom)));
            }
        }

        if (ShownWindow.CanMinimize)
        {
            menu.Add(new MenuItem(words.Minimize, () => ShownWindow.State |= WindowState.Hidden));
        }

        if (ShownWindow.CanMaximize && !IsFilling)
        {
            menu.Add(new MenuItem(words.Maximize, () => ShownWindow.State |= WindowState.Maximized));
        }

        menu.Add(new MenuSeparator());
        menu.Add(new MenuItem(words.Close, ShownWindow.RequestClose));
        if (position is not { } place)
        {
            var (origin, edge) = (GetPositionInWindow(), Edge);
            place = new PointF64(origin.X + (IsRightToLeft ? edge.Right : edge.Left), origin.Y + edge.Top);
        }

        menu.Open(ShownWindow, place);
    }

    /// <summary>Shows the window again after it was put away, as it was before.</summary>
    internal void Restore()
    {
        if (IsOnShelf)
        {
            ShownWindow.State = _restored;
        }

        Area.Inner?.Activate(ShownWindow);
    }

    /// <inheritdoc/>
    void IWindowPlace.ShowBeside(Window window) => Area.Show(window);

    /// <inheritdoc/>
    void IWindowPlace.OnStateChosen(WindowState old)
    {
        _old ??= old;
        if (_held != Edges.None && (IsOnShelf || IsFilling))
        {
            // Somebody else has chosen this, so the hand does not go on.
            End();
        }

        if (IsOnShelf && (old & WindowState.Hidden) == 0)
        {
            _restored = old & (WindowState.Maximized | WindowState.FullScreen);
            Area.Inner?.GoBackFrom(this);
        }

        const WindowState Filling = WindowState.Maximized | WindowState.FullScreen;
        if (_held == Edges.None && ((old ^ ShownWindow.State) & Filling) != 0 && ((old | ShownWindow.State) & WindowState.Hidden) == 0)
        {
            Glide();
        }

        Area.ShowBorders();
        if (Area.Inner is { } inner)
        {
            inner.UpdateStates();
        }
        else
        {
            TellState();
        }
    }

    /// <inheritdoc/>
    void IWindowPlace.OnLevelChanged() => BringToFront();

    /// <inheritdoc/>
    void IWindowPlace.Activate()
    {
        if (IsOnShelf)
        {
            Restore();
        }
        else if (Area.Inner is { } inner)
        {
            inner.Activate(ShownWindow);
        }
        else
        {
            BringToFront();
            Area.SetActive(ShownWindow);
        }
    }

    /// <inheritdoc/>
    void IWindowPlace.Resize(SizeF64 size)
    {
        if (Place != default)
        {
            SetPlace(new RectF64(Place.TopLeft, size));
        }
        else
        {
            // The area has no size yet, and nobody has asked for a place.
            (ShownWindow.Width, ShownWindow.Height) = (size.Width, size.Height);
        }
    }

    /// <inheritdoc/>
    void IWindowPlace.Remove() => Area.Remove(this);

    /// <inheritdoc/>
    void IWindowPlace.Close() => Close();

    /// <summary>Closes the window, also while the area is in no window that is open.</summary>
    internal void Close()
    {
        if (ShownWindow.Application is { } application)
        {
            application.Remove(ShownWindow);
            return;
        }

        if (ShownWindow.IsClosing || !ShownWindow.IsOpen)
        {
            return;
        }

        ShownWindow.IsClosing = true;
        var error = CloseOwned();
        try
        {
            Area.Remove(this);
        }
        catch (Exception exception)
        {
            error ??= ExceptionDispatchInfo.Capture(exception);
        }

        var late = CloseOwned();
        error ??= late;
        late = WindowArea.CloseIn(ShownWindow);
        error ??= late;
        ShownWindow.IsClosing = false;
        ShownWindow.EndOpen();
        try
        {
            ShownWindow.TellClosed();
        }
        catch (Exception exception)
        {
            error ??= ExceptionDispatchInfo.Capture(exception);
        }

        error?.Throw();

        // Others can be on the screen, or in an area that is in a window.
        ExceptionDispatchInfo? CloseOwned()
        {
            var here = Area.CloseOwned(ShownWindow);
            var elsewhere = Application.CurrentOrNull?.RemoveOwned(ShownWindow);
            return here ?? elsewhere;
        }
    }

    /// <inheritdoc/>
    internal override CursorShape? FindCursor(Visual hovered, PointF64 position)
    {
        var edges = _held;
        if (edges == Edges.None)
        {
            if (!ReferenceEquals(hovered, this))
            {
                return null;
            }

            var origin = GetPositionInWindow();
            edges = FindEdges(new PointF64(position.X - origin.X, position.Y - origin.Y));
        }

        return edges switch
        {
            Edges.Left or Edges.Right => CursorShape.ResizeHorizontal,
            Edges.Top or Edges.Bottom => CursorShape.ResizeVertical,
            (Edges.Left | Edges.Top) or (Edges.Right | Edges.Bottom) => Area.IsRightToLeft ? CursorShape.ResizeRising : CursorShape.ResizeFalling,
            (Edges.Right | Edges.Top) or (Edges.Left | Edges.Bottom) => Area.IsRightToLeft ? CursorShape.ResizeFalling : CursorShape.ResizeRising,
            _ => null,
        };
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        _canMoveByContent = false;
        if (e.Button != PointerButton.Left || _held != Edges.None)
        {
            return;
        }

        if (ReferenceEquals(e.Source, this))
        {
            if (FindEdges(e.GetPosition(this)) is not Edges.None and var edges)
            {
                Hold(edges, e.PositionInWindow);
                e.IsHandled = true;
            }
        }
        else if (e.Source.WindowPart == Hosting.WindowPart.Title)
        {
            e.IsHandled = true;
            if (e.ClickCount == 2)
            {
                if (IsFilling)
                {
                    ShownWindow.State &= ~(WindowState.Maximized | WindowState.FullScreen);
                }
                else if (ShownWindow.CanMaximize)
                {
                    ShownWindow.State |= WindowState.Maximized;
                }

                return;
            }

            Hold(Edges.Move, e.PositionInWindow);
        }
        else
        {
            _canMoveByContent = ShownWindow.IsMovedByContent && !IsUsedByDrag(e.Source);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (_held == Edges.None)
        {
            if (!_canMoveByContent || !e.IsDragging || (e.HeldButtons & PointerButtons.Left) == 0)
            {
                return;
            }

            _canMoveByContent = false;
            CapturePointer();
            Hold(Edges.Move, e.PressPositionInWindow);
        }

        e.IsHandled = true;
        if (IsMovedByKeys || e.PositionInWindow == _pointer)
        {
            // The window repeats the last move after a new layout. The hand has not moved then.
            return;
        }

        _pointer = e.PositionInWindow;
        if (IsFilling)
        {
            if (!e.IsDragging)
            {
                return;
            }

            TakeOffEdge();
        }

        var way = new SizeF64(_pointer.X - _press.X, _pointer.Y - _press.Y);
        MoveTo(Area.IsRightToLeft ? new SizeF64(-way.Width, way.Height) : way);
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        _canMoveByContent = false;
        if (e.Button == PointerButton.Left && _held != Edges.None && !IsMovedByKeys)
        {
            e.IsHandled = true;
            End();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled()
    {
        _canMoveByContent = false;
        if (_held != Edges.None && !IsMovedByKeys)
        {
            GoBack();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (_held == Edges.None)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            e.IsHandled = true;
            GoBack();
            return;
        }

        if (!IsMovedByKeys)
        {
            return;
        }

        var step = (e.Modifiers & KeyModifiers.Shift) != 0 ? 1 : 8;
        SizeF64? way = e.Key switch
        {
            Key.Left => new SizeF64(Area.IsRightToLeft ? step : -step, 0),
            Key.Right => new SizeF64(Area.IsRightToLeft ? -step : step, 0),
            Key.Up => new SizeF64(0, -step),
            Key.Down => new SizeF64(0, step),
            _ => null,
        };
        if (way is { } distance)
        {
            e.IsHandled = true;
            _start = Find(Area.Size);
            MoveTo(distance);
        }
        else if (e.Key is Key.Enter or Key.Space)
        {
            e.IsHandled = true;
            End();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnFocusLost()
    {
        if (IsMovedByKeys)
        {
            // The user goes on with something else, and the window stays where it is now.
            IsMovedByKeys = false;
            End();
        }
    }

    private void HoldWithKeys(Edges edges)
    {
        if (_held != Edges.None || IsFilling)
        {
            return;
        }

        Hold(edges, default);
        IsMovedByKeys = true;
        Focus();
        SystemWindow?.ShowFocus();
    }

    private void Hold(Edges edges, PointF64 pointer)
    {
        (_held, _press, _pointer) = (edges, pointer, pointer);
        (_start, _before, _stateBefore) = (Find(Area.Size), Place, ShownWindow.ChosenState);
    }

    /// <summary>A window that fills the area gets its own size below the pointer, which stays at the same part of the title.</summary>
    private void TakeOffEdge()
    {
        var area = Area.Size;
        ShownWindow.State &= ~(WindowState.Maximized | WindowState.FullScreen);
        var place = Find(area);
        var origin = Area.GetPositionInWindow();
        var x = Area.IsRightToLeft ? area.Width - (_press.X - origin.X) : _press.X - origin.X;
        _start = RectF64.FromSize(x - (place.Width * x / Math.Max(1, area.Width)), 0, place.Width, place.Height);
    }

    /// <summary>Moves what the user holds so far from where it was.</summary>
    private void MoveTo(SizeF64 way)
    {
        var area = Area.Size;
        if (_held == Edges.Move)
        {
            // One that is shown smaller because there is no room for it keeps its size.
            SetPlace(new RectF64(Area.KeepIn(_start.Offset(way)).TopLeft, Place.Size));
            return;
        }

        var (left, top, right, bottom) = (_start.Left, _start.Top, _start.Right, _start.Bottom);
        left = (_held & Edges.Left) != 0 ? Math.Max(0, left + way.Width) : left;
        top = (_held & Edges.Top) != 0 ? Math.Max(0, top + way.Height) : top;
        right = Math.Min(area.Width, (_held & Edges.Right) != 0 ? right + way.Width : right);
        bottom = Math.Min(area.Height, (_held & Edges.Bottom) != 0 ? bottom + way.Height : bottom);

        // The other edge stays where it is when the window cannot be smaller or larger.
        var size = LimitSize(new SizeF64(right - left, bottom - top));
        left = (_held & Edges.Left) != 0 ? right - size.Width : left;
        top = (_held & Edges.Top) != 0 ? bottom - size.Height : top;
        var place = Area.KeepIn(RectF64.FromSize(left, top, size.Width, size.Height));

        // In the other direction it keeps what it has where there is room for it.
        var ((x, width), (y, height)) = ((Place.Left, Place.Width), (Place.Top, Place.Height));
        (x, width) = (_held & (Edges.Left | Edges.Right)) != 0 ? (place.Left, place.Width) : (x, width);
        (y, height) = (_held & (Edges.Top | Edges.Bottom)) != 0 ? (place.Top, place.Height) : (y, height);
        SetPlace(RectF64.FromSize(x, y, width, height));
    }

    /// <summary>The hand lets go, and the window stays where it is.</summary>
    internal void End()
    {
        _canMoveByContent = false;
        if (_held != Edges.None)
        {
            LetGo();
            Area.TellPlace(ShownWindow, _before);
        }
    }

    private void GoBack()
    {
        var state = _stateBefore;
        LetGo();
        SetPlace(_before);
        if (ShownWindow.ChosenState != state)
        {
            ShownWindow.State = state;
        }
    }

    private void LetGo()
    {
        _held = Edges.None;
        if (IsMovedByKeys)
        {
            IsMovedByKeys = false;
            SystemWindow?.FocusRoot(ShownWindow);
        }
    }

    private SizeF64 LimitSize(SizeF64 size) => ShownWindow.LimitSize(new SizeF64(Math.Max(size.Width, s_leastSize.Width), Math.Max(size.Height, s_leastSize.Height)));

    /// <summary>Finds which edges are at a place in this visual, in the direction of the text.</summary>
    private Edges FindEdges(PointF64 place)
    {
        if (!CanResize)
        {
            return Edges.None;
        }

        var edge = Edge;
        var edges = (place.X < edge.Left ? Edges.Left : place.X >= edge.Right ? Edges.Right : 0) | (place.Y < edge.Top ? Edges.Top : place.Y >= edge.Bottom ? Edges.Bottom : 0);
        if (edges == Edges.None)
        {
            return Edges.None;
        }

        if ((edges & (Edges.Left | Edges.Right)) == 0)
        {
            edges |= place.X < edge.Left + Corner ? Edges.Left : place.X >= edge.Right - Corner ? Edges.Right : 0;
        }

        if ((edges & (Edges.Top | Edges.Bottom)) == 0)
        {
            edges |= place.Y < edge.Top + Corner ? Edges.Top : place.Y >= edge.Bottom - Corner ? Edges.Bottom : 0;
        }

        if (Area.IsRightToLeft && (edges & (Edges.Left | Edges.Right)) != 0)
        {
            edges ^= Edges.Left | Edges.Right;
        }

        return edges;
    }

    /// <summary>Gets whether a drag from a visual means something else than the window, such as selecting a text.</summary>
    private bool IsUsedByDrag(Visual source)
    {
        for (var visual = source; visual is not null && !ReferenceEquals(visual, this); visual = visual.PlaceParent)
        {
            if (visual.UsesDrag)
            {
                return true;
            }
        }

        return false;
    }
}
