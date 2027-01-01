// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A place in a window with windows in it, which the user moves, resizes, brings to the front, puts away and closes.</summary>
/// <remarks>
/// <code>
/// var desk = new WindowArea();
/// desk.Show(new Window("Note") { Width = 220, Height = 160, Content = new TextBlock("Drag my title.") });
/// </code>
/// <para>
/// A <see cref="Window"/> is the same in an area and on the screen: whoever shows it decides where it is. <see cref="Application.Show(Window)"/> shows it on the screen, and an area shows it in itself.
/// Each of the two also takes a window that is open in the other place. It does not close for this, and all that is in it stays as it is.
/// </para>
/// <para>
/// The windows are always whole in the area. When it gets smaller they come nearer and get smaller, and when there is room again they go back. <see cref="Window.Owner"/>,
/// <see cref="Window.IsModal"/> and <see cref="Window.State"/> mean the same as on the screen, and <see cref="WindowState.Maximized"/> fills the area.
/// </para>
/// <para>
/// Ctrl+F6 goes to the next window, with Shift to the one before, and after the last one to what is outside of them. Ctrl+F4 closes one, and Alt+- (Ctrl+- on a Mac) opens the menu of its title, with which the
/// arrows move and resize it. A key that nobody in a window uses goes to the window around the area, but not from a modal one.
/// </para>
/// <para>When the window around the area closes, it asks and closes those in it first, the last one that was opened before the others.</para>
/// </remarks>
public sealed partial class WindowArea : Visual
{
    // The steps in which one window lies on another one, and the space between two that lie side by side.
    private const double Step = 28;
    private const double Gap = 6;

    // The space between a window and the edge of the area when nobody has given it a place.
    private const double Room = 12;

    private readonly List<WindowBorder> _borders = [];
    private readonly Dictionary<string, RectF64> _places = [];
    private Window[]? _windows;

    // How many windows can still open while others close, in an area that is in no window. The application counts them otherwise.
    private int? _opensLeft;
    private readonly Background _background;
    private WindowShelf? _shelf;

    /// <summary>Initializes a new instance of the <see cref="WindowArea"/> class.</summary>
    public WindowArea()
        : this(isOver: false)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="WindowArea"/> class.</summary>
    /// <param name="isOver">Whether it lies over the content of a window, which is seen and used where no window is.</param>
    internal WindowArea(bool isOver)
    {
        _background = new Background(isOver);
        ClipToBounds = true;
        AddChild(_background);
    }

    /// <summary>
    /// Called when the user has moved a window or changed its size, once at the end of it. It is not called for what the app does, nor when the area itself gets another size.
    /// </summary>
    public event EventHandler<WindowPlaceChangedEventArgs>? PlaceChanged;

    /// <summary>Gets or sets what is behind the windows, or <see langword="null"/>. It has the size of the area.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Content
    {
        get => _background.Content;
        set => _background.Content = value;
    }

    /// <summary>Gets the windows in this area, from the lowest to the one in front. A function that reads it runs again after a change.</summary>
    public IReadOnlyList<Window> Windows
    {
        get
        {
            _ = Children;
            return _windows ??= [.. _borders.Select(static border => border.ShownWindow)];
        }
    }

    /// <summary>
    /// Gets the window in this area that the user has used last, or <see langword="null"/>. It stays when the user goes to something outside of the windows, so a command knows which one is meant.
    /// <see cref="Window.IsActive"/> says whether the user works with it now.
    /// </summary>
    [Bindable]
    public partial Window? ActiveWindow { get; private set; }

    internal List<WindowBorder> Borders => _borders;

    /// <summary>Opens a window in this area, in front of the others.</summary>
    /// <param name="window">
    /// The window. One that is open on the screen or in another area comes here with all that is in it, and with the windows that belong to it. It does not close for this.
    /// </param>
    /// <remarks>
    /// <see cref="Visual.Width"/> and <see cref="Visual.Height"/> are its first size. It opens in the middle of its <see cref="Window.Owner"/>, or of the area. When the area had a window with the same
    /// <see cref="Window.PlacementKey"/>, it opens at the place of this one. <see cref="SetPlace"/> gives it another one.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="window"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The window is around this area, or the window around this area belongs to it.</exception>
    /// <exception cref="InvalidOperationException">
    /// The window is in this area already, has a <see cref="Window.NativeParent"/>, opens, closes or goes to another place at this moment, its owner is not open, the calling thread is not the UI thread, or the windows open new ones again and again while the application ends.
    /// </exception>
    public void Show(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        VerifyAccess();
        if (window.NativeParent is not null)
        {
            throw new InvalidOperationException($"{window} has a NativeParent and cannot be shown in a {nameof(WindowArea)}.");
        }

        if (window.InnerPlace is WindowBorder { Area: var area } && ReferenceEquals(area, this))
        {
            throw new InvalidOperationException($"{window} is in this area already.");
        }

        for (var around = FindAround(); around is not null; around = around.BelongsTo)
        {
            if (ReferenceEquals(around, window))
            {
                throw new ArgumentException($"{this} is in {window}, or in one that belongs to it.", nameof(window));
            }
        }

        var application = SystemWindow?.Application;
        if (application is not null)
        {
            application.VerifyCanOpen(window);
        }
        else
        {
            VerifyCanOpen(window);
        }

        if (!window.IsOpen)
        {
            Open(window, application);
            return;
        }

        // On the way, code of the app can bring this area into a window or out of it.
        new WindowMove(window.Application ?? application ?? Application.CurrentOrNull, other => Open(other, SystemWindow?.Application)).Run(window);
    }

    /// <summary>Opens a window beside a visual, such as a tool beside the button that opens it. <see cref="Show(Window)"/> opens it in the middle of its owner.</summary>
    /// <param name="window">The window. It is not open yet.</param>
    /// <param name="beside">A visual in the same window of the system as the area. The window opens at its end, or at its start when there is no room.</param>
    /// <exception cref="ArgumentNullException"><paramref name="window"/> or <paramref name="beside"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="beside"/> is in another window of the system, or <see cref="Show(Window)"/> does not take the window.</exception>
    /// <exception cref="InvalidOperationException">The window is open already, or <see cref="Show(Window)"/> cannot open it.</exception>
    public void Show(Window window, Visual beside)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(beside);
        VerifyAccess();
        if (window.IsOpen)
        {
            throw new InvalidOperationException($"{window} is open already.");
        }

        if (!ReferenceEquals(beside.SystemWindow, SystemWindow))
        {
            throw new ArgumentException($"{beside} is in another window than {this}.", nameof(beside));
        }

        window.Beside = beside;
        try
        {
            Show(window);
        }
        catch
        {
            window.Beside = null;
            throw;
        }
    }

    /// <summary>Gets the place of a window in this area.</summary>
    /// <param name="window">The window.</param>
    /// <returns>
    /// The place from the corner of the area, with the title. It is where the window stands when it is neither maximized nor put away and the area has room for it. Keep this one to open the window
    /// at the same place another time. It is empty before the area has a size.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="window"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The window is not in this area.</exception>
    public RectF64 GetPlace(Window window) => Find(window).Place;

    /// <summary>Moves a window in this area, and gives it another size.</summary>
    /// <param name="window">The window.</param>
    /// <param name="place">The place from the corner of the area, with the title. The window is shown whole in the area, and within its smallest and its largest size.</param>
    /// <remarks>With the same size only the window moves, and nothing in it is laid out again.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="window"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The window is not in this area, or the place is not finite or has no size.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void SetPlace(Window window, RectF64 place)
    {
        VerifyAccess();
        var border = Find(window);
        if (!double.IsFinite(place.Left + place.Top + place.Right + place.Bottom) || !(place.Width > 0 && place.Height > 0))
        {
            throw new ArgumentException($"{place} is no place for a window.", nameof(place));
        }

        border.SetPlace(place);
    }

    /// <summary>Goes to the window that was opened after the active one. After the last one comes the first. A window that is put away is left out.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void ActivateNext() => ActivateNext(1);

    /// <summary>Goes to the window that was opened before the active one. Before the first one comes the last. A window that is put away is left out.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void ActivatePrevious() => ActivateNext(-1);

    private void ActivateNext(int step)
    {
        VerifyAccess();
        var windows = _borders.Where(border => border.ShownWindow.IsEffectivelyVisible && Inner?.IsBlocked(border.ShownWindow) != true).OrderBy(static border => border.Opened).Select(static border => border.ShownWindow).ToArray();
        if (windows.Length > 0)
        {
            var index = Array.IndexOf(windows, ActiveWindow);
            windows[index < 0 ? (step > 0 ? 0 : windows.Length - 1) : (index + step + windows.Length) % windows.Length].Activate();
        }
    }

    /// <summary>Asks all windows of the area whether they can close, the one that was opened last first, and then closes them. When one says no, all stay.</summary>
    /// <returns>Whether they have closed.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public Task<bool> CloseAllAsync()
    {
        VerifyAccess();
        return Window.CloseAllAsync(this);
    }

    /// <summary>Puts the windows side by side, so that all of them are seen. Those that cannot change their size, and those that belong to another one, stay as they are.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Tile()
    {
        VerifyAccess();
        var windows = FindMovable();
        if (windows.Count == 0 || !HasRoom)
        {
            return;
        }

        var columns = (int)Math.Ceiling(Math.Sqrt(windows.Count));
        var rows = (windows.Count + columns - 1) / columns;
        var size = Bind.Size.Peek();
        var height = (size.Height - (Gap * (rows + 1))) / rows;
        for (var i = 0; i < windows.Count; i++)
        {
            // The last row shares its room, so nothing stays empty.
            var row = i / columns;
            var count = row == rows - 1 ? windows.Count - (row * columns) : columns;
            var width = (size.Width - (Gap * (count + 1))) / count;
            windows[i].Glide();
            windows[i].Place = RectF64.FromSize(Gap + ((i % columns) * (width + Gap)), Gap + (row * (height + Gap)), Math.Max(1, width), Math.Max(1, height));
        }

        InvalidateArrange();
    }

    /// <summary>Puts the windows in steps, so that each title is seen. Those that belong to another one stay as they are.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Cascade()
    {
        VerifyAccess();
        var windows = FindMovable();
        if (windows.Count == 0 || !HasRoom)
        {
            return;
        }

        var size = Bind.Size.Peek();

        // In the order in which they lie on each other: then the lowest title is the one of the window in front.
        windows.Sort((a, b) => _borders.IndexOf(a).CompareTo(_borders.IndexOf(b)));
        var steps = Math.Max(1, (int)((Math.Min(size.Width, size.Height) / 2) / Step));
        for (var i = 0; i < windows.Count; i++)
        {
            var corner = Room + ((i % steps) * Step);
            var place = windows[i].Place;
            windows[i].Glide();
            windows[i].Place = RectF64.FromSize(corner, corner, Math.Min(place.Width, Math.Max(1, size.Width - corner - Room)), Math.Min(place.Height, Math.Max(1, size.Height - corner - Room)));
        }

        InvalidateArrange();
    }

    /// <inheritdoc/>
    /// <remarks>It has only pictures of others. So nothing else in the window is drawn again while the user moves a window.</remarks>
    internal override bool StartsPictures => true;

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        _ = Children;
        var hints = Content is not null ? context.Measure(_background, context.Constraints) : new SizeHints(context.RoundUp(new SizeF64(480, 320)));
        return hints with { Min = SizeF64.Min(hints.Natural, new SizeF64(120, 80)), GrowX = Math.Max(1, hints.GrowX), GrowY = Math.Max(1, hints.GrowY), ShrinkX = 1, ShrinkY = 1, Max = new SizeF64(double.PositiveInfinity, double.PositiveInfinity) };
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        _ = Children;
        var bounds = context.Bounds;
        context.Arrange(_background, bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);

        if (_shelf is { } shelf)
        {
            var height = Math.Min(bounds.Height, context.Measure(shelf, new LayoutConstraints(bounds.Size)).Natural.Height);
            context.Arrange(shelf, new RectF64(bounds.Left, bounds.Bottom - height, bounds.Right, bounds.Bottom), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        for (var i = 0; i < _borders.Count; i++)
        {
            var border = _borders[i];
            if (!border.IsVisible)
            {
                context.Arrange(border, default);
                continue;
            }

            if (border.ShownWindow.SizeToContent)
            {
                border.FitTo(context.Measure(border, LayoutConstraints.Unbounded).Natural);
            }

            var place = border.Find(bounds.Size).Inflate(context.Round(WindowBorder.Grip));
            context.Arrange(border, place, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
    }

    /// <summary>Finds the window that the new code of the app has opened for one of the area before: the one with the same key and title.</summary>
    internal WindowBorder? FindSame(WindowBorder old)
    {
        var index = old.Area._borders.Count(other => IsSame(other, old) && other.Opened < old.Opened);
        return _borders.Where(other => IsSame(other, old)).OrderBy(static other => other.Opened).ElementAtOrDefault(index);

        static bool IsSame(WindowBorder a, WindowBorder b) => a.ShownWindow.PlacementKey == b.ShownWindow.PlacementKey && a.ShownWindow.Title == b.ShownWindow.Title;
    }

    /// <summary>
    /// Takes the windows of the area that was here before a hot reload. Nobody closes one because the developer has changed the code around it. Where the new code has opened the same one, this one gets
    /// the place and the state.
    /// </summary>
    internal void TakeWindows(WindowArea old)
    {
        var borders = old._borders.ToArray();
        var next = new Window[borders.Length];

        // On the way a window forgets that it was put away, also one that comes along with its owner.
        var states = Array.ConvertAll(borders, static border => border.ShownWindow.ChosenState);
        for (var i = 0; i < borders.Length; i++)
        {
            var window = borders[i].ShownWindow;
            next[i] = FindSame(borders[i])?.ShownWindow ?? window;
            if (!ReferenceEquals(next[i], window))
            {
                // The new one is there already, so this one does not come along with its owner.
                window.ChangeOwner(null);
            }
        }

        for (var i = 0; i < borders.Length; i++)
        {
            var (window, place) = (borders[i].ShownWindow, borders[i].Place);
            if (window.Owner is { } owner && Array.FindIndex(borders, border => ReferenceEquals(border.ShownWindow, owner)) is var index and >= 0 && ReferenceEquals(next[i], window))
            {
                window.ChangeOwner(next[index]);
            }

            if (ReferenceEquals(next[i], window) && ReferenceEquals((window.InnerPlace as WindowBorder)?.Area, old))
            {
                Show(window);
            }

            if (!IsHere(next[i]))
            {
                // Code of the app has closed it on the way of another one, or has shown it elsewhere.
                continue;
            }

            if (place != default)
            {
                SetPlace(next[i], place);
            }

            next[i].State = states[i];
        }

        foreach (var (key, place) in old._places)
        {
            _places.TryAdd(key, place);
        }

        foreach (var window in next)
        {
            if (IsHere(window))
            {
                Find(window).BringToFront();
            }
        }

        bool IsHere(Window window) => ReferenceEquals((window.InnerPlace as WindowBorder)?.Area, this);
    }

    /// <inheritdoc/>
    internal override void StartBuild(Window window) => InnerWindows.Get(window).Add(this);

    /// <inheritdoc/>
    internal override void EndBuild() => (SystemWindow?.Inner as InnerWindows)?.Remove(this);

    private bool HasRoom => Bind.Size.Peek() is { Width: > 0, Height: > 0 };

    internal InnerWindows? Inner => SystemWindow?.Inner as InnerWindows;

    /// <summary>Gets the window around this area, also before that one is open.</summary>
    internal Window? FindAround()
    {
        for (var visual = Parent; visual is not null; visual = visual.Parent)
        {
            if (visual is Window window)
            {
                return window;
            }
        }

        return null;
    }

    internal void SetActive(Window window) => ActiveWindow = window;

    /// <summary>Opens a window that stands nowhere.</summary>
    internal void Open(Window window, Application? application)
    {
        window.BeginOpen();
        var border = new WindowBorder(this, window);
        window.SetPlace(border);
        window.IsOpening = true;
        try
        {
            border.Take();
            if (window.PlacementKey is { } key && _places.TryGetValue(key, out var place))
            {
                border.SetPlace(place);
            }

            if (window.Seen is { } seen && ReferenceEquals(seen.View, SystemWindow?.View) && HasRoom)
            {
                // It stays where the user sees it.
                border.SetPlace(KeepIn(ToWindow(seen.Place, isBack: true)));
            }

            window.Seen = null;
            if (border.Place != default)
            {
                window.Beside = null;
            }

            _borders.Insert(FindTop(border), border);
            InsertChild(IndexOfFirst + _borders.IndexOf(border), border);
            border.KeepReadyToGlide();
        }
        catch
        {
            // This error counts, and not another one that comes out of it.
            window.IsOpening = false;
            try
            {
                Remove(border);
            }
            catch (Exception)
            {
            }

            application?.RemoveOpen(window);
            window.EndOpen();
            CloseIn(window);
            if (application is not null)
            {
                application.RemoveOwned(window);
            }
            else
            {
                CloseOwned(window);
            }

            throw;
        }

        OnWindowsChanged();
        if (application is null)
        {
            ShowBorders();
            window.IsOpening = false;
            if (window.HasToClose)
            {
                border.Close();
            }

            ActiveWindow = window.IsOpen ? window : ActiveWindow;
            return;
        }

        application.FinishOpen(window);
        if (window.IsOpen && ReferenceEquals(window.InnerPlace, border))
        {
            ShowBorders();
            border.PlaceNow();
            Inner?.Activate(window);
        }
    }

    /// <summary>Takes a window out, with all that is in it. It stays open for the one who calls this.</summary>
    /// <remarks>The window is gone in each case. Code of the app that fails on the way lets the first error come out at the end.</remarks>
    internal void Remove(WindowBorder border)
    {
        var inner = Inner;
        ExceptionDispatchInfo? error = null;
        if (_borders.Contains(border))
        {
            // The user cannot go on with it, and the keyboard goes to the next one while this one is still there.
            Try(border.End);
            if (border.ShownWindow.PlacementKey is { } key && border.Place != default)
            {
                _places[key] = border.Place;
            }

            Try(() => inner?.GoBackFrom(border));
        }

        _borders.Remove(border);
        if (ReferenceEquals(border.Parent, this))
        {
            Try(() => RemoveChild(border));
            Try(() => inner?.Forget(border));
        }

        Try(border.Release);
        if (ReferenceEquals(ActiveWindow, border.ShownWindow))
        {
            ActiveWindow = _borders.Count == 0 ? null : _borders.MaxBy(static other => other.LastUse)!.ShownWindow;
        }

        OnWindowsChanged();
        ShowBorders();
        error?.Throw();

        void Try(Action step)
        {
            try
            {
                step();
            }
            catch (Exception exception)
            {
                error ??= ExceptionDispatchInfo.Capture(exception);
            }
        }
    }

    /// <summary>Closes the windows of this area that belong to another one, the last one first, while the area is in no window.</summary>
    /// <returns>The first error.</returns>
    internal ExceptionDispatchInfo? CloseOwned(Window owner) => Close(border => ReferenceEquals(border.ShownWindow.Owner, owner));

    /// <summary>Closes all windows in the areas of a visual, whose own window has closed. The application does not know those in an area that is in no window.</summary>
    /// <returns>The first error.</returns>
    internal static ExceptionDispatchInfo? CloseIn(Visual visual)
    {
        var error = (visual as WindowArea)?.Close(static _ => true);
        for (var i = 0; i < visual.UntrackedChildren.Length; i++)
        {
            var next = CloseIn(visual.UntrackedChildren[i]);
            error ??= next;
        }

        return error;
    }

    private ExceptionDispatchInfo? Close(Predicate<WindowBorder> isWanted)
    {
        if (_borders.Count == 0)
        {
            return null;
        }

        // Each one can open another one.
        ExceptionDispatchInfo? error = null;
        var opensLeft = _opensLeft;
        _opensLeft ??= Application.MaxOpensAtEnd;
        while (_borders.FindLast(border => isWanted(border) && border.ShownWindow is { IsClosing: false, IsMoving: false }) is { } next)
        {
            try
            {
                next.ShownWindow.IsOpening = false;
                next.Close();
            }
            catch (Exception exception)
            {
                error ??= ExceptionDispatchInfo.Capture(exception);
            }
        }

        _opensLeft = opensLeft is null ? null : _opensLeft;
        return error;
    }

    /// <summary>Does what <see cref="Application.VerifyCanOpen"/> does, for an area that is in no window. The owner can open later, together with the area.</summary>
    private void VerifyCanOpen(Window window)
    {
        window.VerifyCanGo();

        if (_opensLeft-- <= 0)
        {
            throw new InvalidOperationException($"{window} cannot be opened: others close, and open new ones again and again.");
        }
    }

    /// <summary>Puts a window above the others of its kind, and those that belong to it above it.</summary>
    internal void BringToFront(WindowBorder border)
    {
        var count = _borders.Count;
        var order = ArrayPool<WindowBorder>.Shared.Rent(count);
        try
        {
            // The owner comes with its windows, and this one is the last of them, below its own.
            var index = 0;
            for (var level = 0; level <= WindowBorder.HighestLevel; level++)
            {
                Add(Part.Others, level, ref index);
                Add(Part.Family, level, ref index);
                if (border.Level == level)
                {
                    order[index++] = border;
                }

                Add(Part.Owned, level, ref index);
            }

            if (!order.AsSpan(0, count).SequenceEqual(CollectionsMarshal.AsSpan(_borders)))
            {
                order.AsSpan(0, count).CopyTo(CollectionsMarshal.AsSpan(_borders));
                Reorder();
                OnWindowsChanged();
            }
        }
        finally
        {
            ArrayPool<WindowBorder>.Shared.Return(order, clearArray: true);
        }

        void Add(Part part, int level, ref int index)
        {
            foreach (var other in _borders)
            {
                if (other.Level == level && !ReferenceEquals(other, border) && part == (!ReferenceEquals(other.Root, border.Root) ? Part.Others : other.BelongsTo(border) ? Part.Owned : Part.Family))
                {
                    order[index++] = other;
                }
            }
        }
    }

    /// <summary>What another window is for the one that comes to the front.</summary>
    private enum Part
    {
        /// <summary>It has nothing to do with it.</summary>
        Others,

        /// <summary>It has the same owner in the end.</summary>
        Family,

        /// <summary>It belongs to it.</summary>
        Owned,
    }

    /// <summary>Shows and hides the windows, after one was put away or has come back. Those that belong to it go with it.</summary>
    internal void ShowBorders()
    {
        foreach (var border in _borders)
        {
            border.IsVisible = !border.IsPutAway;
        }

        if (_shelf is null && _borders.Exists(static border => border.IsOnShelf))
        {
            _shelf = new WindowShelf();
            InsertChild(1, _shelf);
        }

        _shelf?.Show(_borders);
        InvalidateArrange();
    }

    /// <summary>Gives each window its state.</summary>
    /// <param name="active">The window with which the user works, or <see langword="null"/>.</param>
    internal void ShowStates(Window? active)
    {
        foreach (var border in _borders)
        {
            border.ShowState(isActive: border.ShownWindow.IsSelfOrAround(active));
        }
    }

    /// <summary>Tells one window that its state has changed.</summary>
    /// <returns>Whether there was one.</returns>
    internal bool TellState()
    {
        foreach (var border in _borders)
        {
            if (border.TellState())
            {
                return true;
            }
        }

        return false;
    }

    internal void TellPlace(Window window, RectF64 from)
    {
        if (GetPlace(window) is var to && to != from)
        {
            PlaceChanged?.Invoke(this, new WindowPlaceChangedEventArgs(window, from, to));
        }
    }

    /// <summary>Finds the first place for a window: in the middle of its owner or of the area, and not exactly on another one.</summary>
    internal RectF64 FindPlace(WindowBorder border, SizeF64 size)
    {
        var area = Bind.Size.Peek();
        size = new SizeF64(Math.Min(size.Width, Math.Max(1, area.Width - (2 * Room))), Math.Min(size.Height, Math.Max(1, area.Height - (2 * Room))));
        if (border.ShownWindow.TakeStart(GetPositionInWindow()) is { Changes: not 0 } start)
        {
            var found = start.Find(size, new RectF64(default, area));

            // A place in the area counts from the start of the text.
            return KeepIn(IsRightToLeft ? RectF64.FromSize(area.Width - found.Right, found.Top, size.Width, size.Height) : found);
        }

        if (border.ShownWindow is { IsTool: true, Owner.InnerPlace: WindowBorder { Place: var side } main } && ReferenceEquals(main.Area, this) && side != default)
        {
            return KeepIn(Window.GetPlaceOfTool(side, isRightToLeft: false).Find(size, new RectF64(default, area)));
        }

        var middle = border.ShownWindow.Owner?.InnerPlace is WindowBorder { Place: var owner } other && ReferenceEquals(other.Area, this) && owner != default ? owner.Center : new PointF64(area.Width / 2, area.Height / 2);
        var place = KeepIn(RectF64.FromSize(Math.Round(middle.X - (size.Width / 2)), Math.Round(middle.Y - (size.Height / 2)), size.Width, size.Height));
        for (var i = 0; i < _borders.Count && _borders.Exists(IsBelow); i++)
        {
            var next = KeepIn(RectF64.FromSize(place.Left + Step, place.Top + Step, size.Width, size.Height));
            if (next.TopLeft == place.TopLeft)
            {
                // The corner is reached, and the next one begins at the other corner.
                next = RectF64.FromSize(Room, Room, size.Width, size.Height);
            }

            place = next;
        }

        return place;

        bool IsBelow(WindowBorder other) => !ReferenceEquals(other, border) && !other.IsPutAway && other.Place != default && Math.Abs(other.Place.Left - place.Left) < Step / 2 && Math.Abs(other.Place.Top - place.Top) < Step / 2;
    }

    /// <summary>Gets where a place of this area is in the window of the system, or the other way round. A place counts from the start of the text, and the window from the left.</summary>
    internal RectF64 ToWindow(RectF64 place, bool isBack = false)
    {
        var (origin, width) = (GetPositionInWindow(), Bind.Size.Peek().Width);
        place = isBack ? place.Offset(new SizeF64(-origin.X, -origin.Y)) : place;
        place = IsRightToLeft ? RectF64.FromSize(width - place.Right, place.Top, place.Width, place.Height) : place;
        return isBack ? place : place.Offset(new SizeF64(origin.X, origin.Y));
    }

    /// <summary>Moves a place so far that all of it is in the area, or its upper left corner when it is too large.</summary>
    internal RectF64 KeepIn(RectF64 place)
    {
        var area = Bind.Size.Peek();
        return RectF64.FromSize(Math.Max(0, Math.Min(place.Left, area.Width - place.Width)), Math.Max(0, Math.Min(place.Top, area.Height - place.Height)), place.Width, place.Height);
    }

    // The content and the shelf come before the windows.
    private int IndexOfFirst => _shelf is null ? 1 : 2;

    private void Reorder()
    {
        var (first, count) = (IndexOfFirst, _borders.Count);
        var children = ArrayPool<Visual>.Shared.Rent(first + count);
        try
        {
            UntrackedChildren[..first].CopyTo(children);
            for (var i = 0; i < count; i++)
            {
                children[first + i] = _borders[i];
            }

            SetChildren(children.AsSpan(0, first + count));
        }
        finally
        {
            ArrayPool<Visual>.Shared.Return(children, clearArray: true);
        }
    }

    private int FindTop(WindowBorder border)
    {
        // Where it comes to lie is decided when it gets the keyboard. Until then it is below those that have to stay above.
        var index = _borders.Count;
        while (index > 0 && _borders[index - 1].Level > border.Level)
        {
            index--;
        }

        return index;
    }

    private void OnWindowsChanged() => _windows = null;

    private List<WindowBorder> FindMovable()
    {
        // Code of the app hears of the new states, and can open and close windows.
        var windows = new List<WindowBorder>();
        foreach (var border in _borders.ToArray())
        {
            if (_borders.Contains(border) && border.IsVisible && border.CanTile)
            {
                border.ShownWindow.State &= ~(WindowState.Maximized | WindowState.FullScreen);
                windows.Add(border);
            }
        }

        windows.RemoveAll(border => !_borders.Contains(border));

        // In the order in which they were opened, so doing it again changes nothing.
        windows.Sort(static (a, b) => a.Opened.CompareTo(b.Opened));
        return windows;
    }

    private WindowBorder Find(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        return window.InnerPlace is WindowBorder border && ReferenceEquals(border.Area, this) ? border : throw new ArgumentException($"{window} is not in this area.", nameof(window));
    }
    /// <summary>What is behind the windows. It has pictures of its own, and shows the chassis where the app has nothing, or nothing when it lies over something.</summary>
    private sealed class Background(bool isOver) : Visual
    {
        public Visual? Content
        {
            get => GetOnlyChild();
            set => SetOnlyChild(value);
        }

        internal override bool StartsPictures => true;

        protected override SizeHints OnMeasure(MeasureContext context) => Content is { } content ? context.Measure(content, context.Constraints) : default;

        protected override void OnArrange(ArrangeContext context)
        {
            if (Content is { } content)
            {
                context.Arrange(content, context.Bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            }
        }

        protected override void OnRender(DrawContext context)
        {
            if (Content is null && !isOver)
            {
                context.Fill(context.Bounds, ThemeColor.Chassis);
            }

            base.OnRender(context);
        }
    }
}
