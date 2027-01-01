// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Docking;

/// <summary>Panes with tabs that the user drags beside each other and to the edges: documents in the middle, and tools at the four sides.</summary>
/// <remarks>
/// <code>
/// var dock = new DockView(key => key.Name switch
/// {
///     "files" => new DockPane("Files", () => new FileTree(folder)) { Icon = Icons.Folder },
///     _ => new DockPane(key.Name, () => new Editor(key.Name)) { IsDocument = true },
/// })
/// {
///     Layout = new DockLayout(new DockGroup("Program.cs", "readme.md")).WithTools(DockSide.Left, "files", 260),
/// };
/// </code>
/// <para>
/// Where everything is, is one value, the <see cref="Layout"/>. The user changes it, and so can the app. The content of a pane is made when somebody sees it for the first time, and from then on
/// it is moved and never made again.
/// </para>
/// </remarks>
public sealed partial class DockView : Visual, IDockRoom
{
    private static readonly SizeF64 s_minGroup = new(120, 84);

    private readonly Func<DockKey, DockPane?> _create;

    // What the app has said of each name. Without a pane it is not there now.
    private readonly Dictionary<DockKey, DockPane?> _panes = [];
    private readonly Dictionary<Tab, DockPane> _byTab = [];

    // The groups that were seen, by their number in the layout.
    private readonly Dictionary<int, TabView> _rows = [];
    // The place of the main window. The strips lie over its sides.
    private readonly DockGround _main;

    private DockUpdate? _update;
    private DockKey? _focusNext;
    private bool _focusesBack;

    // The pane that was used last.
    private DockKey? _usedKey;

    // What has the keyboard now, or had it last in this view.
    private Visual? _lastInPeek;

    // What the code of the app says.
    private DockLayout? _first;

    // The layout of which the app has heard.
    private DockLayout? _told;

    // Those that the layout does not have any more, until the app has heard of it.
    private readonly Dictionary<DockKey, DockPane> _gone = [];

    /// <summary>Initializes a new instance of the <see cref="DockView"/> class.</summary>
    /// <param name="create">Says what a pane is, once for each name that the layout has. It returns <see langword="null"/> for one that is not there now, whose place is kept. See <see cref="Refresh"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="create"/> is <see langword="null"/>.</exception>
    public DockView(Func<DockKey, DockPane?> create)
    {
        ArgumentNullException.ThrowIfNull(create);
        _create = create;
        (_left, _right) = (new DockStrip(this), new DockStrip(this));
        _main = new DockGround(this, windowId: null);
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        AddCommands();
        this.Watch(() => Layout, OnLayoutChanged);
        this.Watch(
            () =>
            {
                // It begins and ends with another version.
                ReadPanes();
                return _drag is not { } drag || CanGo(drag);
            },
            _ => PreviewAgain());
        this.Watch(() => ActivePane is { WantsAttention: true } pane ? pane : null, static pane => pane?.WantsAttention = false);
    }

    /// <summary>Gets or sets where everything is. When it follows a function, only the app changes it.</summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    /// <remarks>When a pane goes that has the keyboard, its neighbor gets it and is the active one from then on. One that only moves stays the active one.</remarks>
    [Bindable(Kind = PropertyKind.Content, IsCorrected = true)]
    public partial DockLayout Layout { get; set; } = DockLayout.Empty;

    /// <summary>Gets the pane that had the keyboard last, or <see langword="null"/>. A function that reads it runs again when it changes.</summary>
    public DockPane? ActivePane => FindRecent(documentsOnly: false);

    /// <summary>
    /// Gets the document that had the keyboard last, or the first one that is seen while nobody has used one, or <see langword="null"/> without documents. It stays the same while a tool has the
    /// keyboard.
    /// </summary>
    public DockPane? ActiveDocument => FindRecent(documentsOnly: true);

    /// <summary>Gets all panes that are open and that the app has, wherever they are. A function that reads them runs again when they change.</summary>
    public IEnumerable<DockPane> Panes
    {
        get
        {
            _ = Version;
            foreach (var item in Layout.Items)
            {
                if (!item.IsClosed && Find(item.Key) is { } pane)
                {
                    yield return pane;
                }
            }
        }
    }

    /// <summary>Gets or sets what is in the middle while no document is open, such as how to open one. By default <see langword="null"/>.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial Visual? EmptyContent { get; set; }

    /// <summary>Called for each pane that was opened, closed or moved, whoever did it. What is there at the start, and what a drag only shows, is not told.</summary>
    public event Action<DockChange>? Changed;

    /// <summary>Gets whether the user can change the layout.</summary>
    internal bool CanChange => Bind.Layout.CanWrite;

    // What is shown while something is dragged, or null.
    [Bindable(Kind = PropertyKind.Content)]
    private partial DockLayout? Previewed { get; set; }

    [Bindable]
    private partial int Version { get; set; }

    /// <summary>Finds a pane.</summary>
    /// <param name="key">Its name.</param>
    /// <returns>The pane, or <see langword="null"/> when the app does not have it now.</returns>
    public DockPane? Find(DockKey key)
    {
        if (_panes.TryGetValue(key, out var pane))
        {
            return pane;
        }

        using var untracked = Run.Untracked();
        pane = _create(key);
        pane?.Name(key);
        _panes.Add(key, pane);
        return pane;
    }

    /// <summary>Asks again what a pane is, when it has come or gone, such as with a plugin. One that is there stays when the app gives the same one again.</summary>
    /// <param name="key">Its name.</param>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Refresh(DockKey key)
    {
        VerifyAccess();
        if (_panes.Remove(key, out var old) && !ReferenceEquals(Find(key), old))
        {
            Forget(old);
        }

        Version++;
    }

    /// <summary>Shows a pane wherever it is, and gives it the keyboard. When the layout does not have it, it goes to a place.</summary>
    /// <param name="item">The pane.</param>
    /// <param name="place">Where it goes when the layout does not have it.</param>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the layout follows a function.</exception>
    public void Show(DockItem item, DockPlace place) => Show(item, place, takesFocus: true);

    /// <summary>Shows a pane wherever it is. When the layout does not have it, it goes to a place.</summary>
    /// <param name="item">The pane. One with <see cref="DockItem.IsPreview"/> takes the place of the last preview, except when that has changes that are not saved.</param>
    /// <param name="place">Where it goes when the layout does not have it.</param>
    /// <param name="takesFocus">Whether it gets the keyboard. Without it, the keyboard stays where it is, and the active pane too as long as it is seen.</param>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the layout follows a function.</exception>
    public void Show(DockItem item, DockPlace place, bool takesFocus)
    {
        VerifyAccess();
        var layout = Bind.Layout.Peek();
        foreach (var known in layout.Items)
        {
            // Somebody can have written in it since the last frame, and then its tab has not heard of it yet.
            if (known.IsPreview && Find(known.Key) is { IsChanged: true })
            {
                layout = layout.WithItem(known with { IsPreview = false });
            }
        }

        var next = layout.Show(item, place);
        if (takesFocus)
        {
            Layout = next;
            FocusLater(item.Key);
            return;
        }

        // The user goes on in the pane with the keyboard, unless the new one is in its place.
        Layout = layout.Recent is [var active, ..] && next.GroupOf(active)?.Selected == active && !next.IsCovered(active) ? next.Activate(active) : next;
        Restore(item.Key);
    }

    /// <summary>Shows a pane that the layout has, wherever it is, and gives it the keyboard.</summary>
    /// <param name="key">Its name.</param>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the layout follows a function.</exception>
    public void Show(DockKey key)
    {
        if (Bind.Layout.Peek().GroupOf(key) is not null)
        {
            Show(new DockItem(key), default);
        }
    }

    /// <inheritdoc/>
    bool IDockRoom.IsThere(DockKey key) => Find(key) is not null;

    /// <inheritdoc/>
    SizeF64 IDockRoom.GetMinSize(DockGroup group)
    {
        // The largest of all panes, so that nothing jumps when another tab opens.
        var size = s_minGroup;
        foreach (var item in group.Items)
        {
            if (!item.IsClosed && Find(item.Key) is { } pane)
            {
                size = SizeF64.Max(size, new SizeF64(pane.MinWidth, pane.MinHeight));
            }
        }

        return size;
    }

    private void OnLayoutChanged(DockLayout next)
    {
        PreviewAgain();
        if (_drag is null && Bind.Peeked.Peek() is { } peeked)
        {
            // Another tab of the same group is above the others now, or it was closed, or it is back at its place.
            Peeked = GetPeeked(next, peeked) is null ? null : next.GroupOf(peeked)!.Selected;
        }

        var before = _told;
        _told = next;
        if (Changed is not { } changed || before is null)
        {
            _gone.Clear();
            return;
        }

        foreach (var item in before.Items)
        {
            if (!item.IsClosed && next.Find(item.Key) is not { IsClosed: false } && (_panes.GetValueOrDefault(item.Key) ?? _gone.GetValueOrDefault(item.Key)) is { } pane)
            {
                changed(new DockChange(pane, DockChangeKind.Closed));
            }
        }

        _gone.Clear();

        foreach (var item in next.Items)
        {
            if (item.IsClosed || Find(item.Key) is not { } pane)
            {
                continue;
            }

            if (before.Find(item.Key) is not { IsClosed: false })
            {
                changed(new DockChange(pane, DockChangeKind.Opened));
            }
            else if (before.GroupOf(item.Key)!.Id != next.GroupOf(item.Key)!.Id || before.SideOf(item.Key) != next.SideOf(item.Key) || before.WindowOf(item.Key)?.Id != next.WindowOf(item.Key)?.Id)
            {
                changed(new DockChange(pane, DockChangeKind.Moved));
            }
        }
    }

    /// <summary>The user has moved a tab in its row.</summary>
    internal void OnTabMoved(TabView view, Tab tab)
    {
        if (_byTab.TryGetValue(tab, out var pane) && CanLift(pane))
        {
            using var untracked = Run.Untracked();
            var index = view.IndexOf(tab);
            var place = index + 1 < view.Tabs.Count ? DockPlace.Before(_byTab[view.Tabs[index + 1]].Key) : index > 0 ? DockPlace.With(_byTab[view.Tabs[index - 1]].Key) : (DockPlace?)null;
            if (place is { } wanted && Bind.Layout.Peek().Move(pane.Key, wanted) is var next && IsAccepted([pane], next))
            {
                Change(next, [pane]);
            }
        }

        // The rules can want another order, such as pinned tabs first.
        Version++;
    }

    /// <inheritdoc/>
    private protected override void OnUsed(Visual source)
    {
        // The strips know themselves what their icons do.
        if (CanUse(source) && Bind.Peeked.Peek() is not null && _main.PeekView is not null && !_main.IsInPeek(source) && !_left.IsSelfOrAround(source) && !_right.IsSelfOrAround(source))
        {
            Peeked = null;
        }
    }

    // The wheel also scrolls what is not active.
    private bool CanUse(Visual source) => source is not ScrollViewer && !IsHandedOver(source) && CanChange && Bind.Previewed.Peek() is null;

    /// <summary>
    /// Gets whether a visual has got the keyboard only because another one has gone. The user has not gone there, so this counts only when the pane that was used last is not seen any more, and
    /// no other one waits for the keyboard.
    /// </summary>
    private bool IsHandedOver(Visual source)
        => source.SystemWindow is { IsHandingFocusOver: true } && (_focusesBack || _focusNext is not null || (_usedKey is { } used && IsSeen(Bind.Layout.Peek(), used)));

    /// <summary>The user does something in a pane, in whichever window.</summary>
    internal void OnPaneUsed(Visual source)
    {
        if (!CanUse(source))
        {
            return;
        }

        foreach (var view in _rows.Values)
        {
            if (view.IsSelfOrAround(source) && view.Bind.SelectedTab.Peek() is { } tab && _byTab.TryGetValue(tab, out var pane))
            {
                _usedKey = pane.Key;
                Layout = Bind.Layout.Peek().Activate(pane.Key);
                return;
            }
        }
    }

    /// <inheritdoc/>
    internal override void OnFocusLeft(Visual? next)
    {
        if (next is not null && Bind.Peeked.Peek() is not null && _main.PeekView is { Window: not null } above && !Window.IsInPlace(above, next) && Window.IsInPlace(above, _lastInPeek))
        {
            Peeked = null;
        }

        _lastInPeek = next;
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (e is { Key: Key.Escape, Modifiers: KeyModifiers.None } && Bind.Peeked.Peek() is not null)
        {
            e.IsHandled = true;
            ClosePeek();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        // What the code says of the layout now comes first when it says something else than before.
        if (old is DockView view && CanChange && view._first is { } first && first.Equals(_first ?? Bind.Layout.Peek()))
        {
            TakeLayouts(view);
            Layout = view.Bind.Layout.Peek();
        }
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.Group;

    /// <inheritdoc/>
    internal override void StartBuild(Window window)
    {
        _update = new DockUpdate(this, Update);
        window.Queue.Enqueue(_update);
        StartWindows();
    }

    /// <inheritdoc/>
    internal override void EndBuild()
    {
        _update?.Dispose();
        _update = null;
        EndWindows();
    }

    /// <inheritdoc/>
    internal override IEnumerable<Run> GetRuns() => _update is null ? base.GetRuns() : base.GetRuns().Prepend(_update);

    /// <summary>Gets the sizes of an area. It has none of its own: the layout divides what there is.</summary>
    internal static SizeHints Hints => new() { Min = s_minGroup, Natural = new SizeF64(960, 640), Max = new SizeF64(double.PositiveInfinity, double.PositiveInfinity), GrowX = 1, GrowY = 1, ShrinkX = 1, ShrinkY = 1 };

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context) => Hints;

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        _ = Children;
        var (bounds, strip) = (context.Bounds, GetStripWidth(context));
        if (ReferenceEquals(_left.Parent, this))
        {
            context.Arrange(_left, new RectF64(0, 0, strip, bounds.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        if (ReferenceEquals(_right.Parent, this))
        {
            context.Arrange(_right, new RectF64(bounds.Width - strip, 0, bounds.Width, bounds.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        if (ReferenceEquals(_main.Parent, this))
        {
            // It is as large as the view also below the strips. So nothing of it moves for the pointer when a drag shows one that comes.
            context.Arrange(_main, bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            if (_area is not null)
            {
                context.Arrange(_area, GetAreas(context).Now, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            }
        }
    }

    /// <summary>Gets how wide a strip is. Two of them always fit into the view.</summary>
    private static double GetStripWidth(ArrangeContext context) => Math.Min(DockStrip.GetWidth(context), Math.Floor(context.Bounds.Width / 2));

    /// <summary>Gets the room between the strips: as the layout has it, and as a drag shows it.</summary>
    internal (RectF64 Now, RectF64 Shown) GetAreas(ArrangeContext context)
    {
        var (bounds, strip) = (new RectF64(default, context.Bounds.Size), GetStripWidth(context));
        return (GetArea(LayoutStrips), GetArea(ShownStrips));

        RectF64 GetArea((bool Left, bool Right) strips)
        {
            var left = strips.Left ? strip : 0;
            return new RectF64(left, 0, Math.Max(left, bounds.Width - (strips.Right ? strip : 0)), bounds.Height);
        }
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        // A folded tool comes out from below its strip.
        var children = Children;
        for (var i = children.Length - 1; i >= 0; i--)
        {
            if (!ReferenceEquals(children[i], _area))
            {
                context.Draw(children[i]);
            }
        }

        if (_area is { } area && ReferenceEquals(area.Parent, this))
        {
            context.Draw(area);
        }
    }

    /// <summary>Gets the layout that the user sees, with what a drag would do.</summary>
    internal DockLayout Shown => Previewed ?? Layout;

    /// <summary>Gets the folded tool that somebody wants to see.</summary>
    internal DockKey? PeekedKey => Peeked;

    /// <summary>Gets the same without hearing of the next one.</summary>
    internal DockKey? PeekedNow => Bind.Peeked.Peek();

    /// <summary>Hears of it when a pane says something else of itself.</summary>
    internal void ReadPanes() => _ = Version;

    /// <summary>Gets the row of a group that was seen.</summary>
    internal TabView? FindRow(int id) => _rows.GetValueOrDefault(id);

    /// <summary>Gets the pane of a tab.</summary>
    internal DockPane GetPane(Tab tab) => _byTab[tab];

    /// <summary>Decides which icons are at the edges.</summary>
    private void Update()
    {
        var (layout, shown, strips, above) = (Layout, Shown, Strips, Peeked);
        ReadPanes();
        _first ??= layout;
        using var untracked = Run.Untracked();
        var children = new List<Visual>();
        UpdateStrips(shown, strips, GetPeeked(shown, above), children);
        LayoutStrips = ReferenceEquals(layout, shown) ? ShownStrips : (HasIcons(layout, strips, DockSide.Left) || HasIcons(layout, strips, DockSide.Top) || HasIcons(layout, strips, DockSide.Bottom), HasIcons(layout, strips, DockSide.Right));
        children.Add(_main);
        if (_area is not null)
        {
            children.Add(_area);
        }

        SetChildren(CollectionsMarshal.AsSpan(children));
    }

    /// <summary>Gets the folded tool that is above the others.</summary>
    internal DockKey? GetPeeked(DockLayout layout, DockKey? wanted)
        => Lifted is null && wanted is { } key && layout.GroupOf(key) is { IsFolded: true } group && group.Items[group.IndexOf(key)] is { IsClosed: false } && Find(key) is not null ? key : (DockKey?)null;

    /// <summary>Takes the tabs out of their rows that go somewhere else, because a tab is in one row only.</summary>
    internal void PrepareRows(DockLayout layout)
    {
        KeepRows(layout);
        foreach (var (id, row) in _rows)
        {
            var group = FindGroup(layout, id);
            for (var i = row.Tabs.Count - 1; i >= 0; i--)
            {
                var pane = _byTab[row.Tabs[i]];
                if (Lifted?.Has(pane.Key) == true || group is null || layout.IndexIn(group, pane.Key) is not (>= 0 and var index) || group.Items[index].IsClosed || !ReferenceEquals(Find(pane.Key), pane))
                {
                    row.Remove(row.Tabs[i]);
                }
            }

            if (group is null)
            {
                _rows.Remove(id);
            }
        }
    }

    /// <summary>A window has its groups now.</summary>
    internal void EndUpdate(DockGround ground, DockLayout layout)
    {
        foreach (var row in _rows.Values)
        {
            if (ReferenceEquals(row.Parent, ground) || row.Parent is null)
            {
                row.IsAbove = ReferenceEquals(row, ground.PeekView);
                row.IsFloating = ground.IsInside;
                (row.EndPart as DockHead)?.Show(row.OpenTab is { } tab && _byTab.TryGetValue(tab, out var pane) ? pane.Tools : null, row.IsAbove);
            }
        }

        ForgetGone(layout);
        if (Lifted is null)
        {
            MoveFocus(ground, layout);
        }
    }

    /// <summary>
    /// Another layout, such as a named one or one from a file, has groups of its own. One that has the open pane of a group that was seen goes on with its row, so it moves to its next place and
    /// is not made again.
    /// </summary>
    private void KeepRows(DockLayout layout)
    {
        foreach (var group in layout.Groups)
        {
            if (group.IsFolded || _rows.ContainsKey(group.Id))
            {
                continue;
            }

            foreach (var (id, row) in _rows)
            {
                if (row.OpenTab is { } tab && _byTab.TryGetValue(tab, out var pane) && layout.IndexIn(group, pane.Key) >= 0 && FindGroup(layout, id) is null)
                {
                    _rows.Remove(id);
                    _rows.Add(group.Id, row);
                    break;
                }
            }
        }
    }

    /// <summary>Gives the keyboard to the pane that should have it from this frame on.</summary>
    private void MoveFocus(DockGround ground, DockLayout layout)
    {
        if (_focusNext is { } next)
        {
            if (IsSeen(layout, next))
            {
                if (IsHere(next))
                {
                    FieldHelper.Clear(ref _focusNext);
                    BringToFront(ground);
                    ground.Focus(_rows[layout.GroupOf(next)!.Id]);
                }

                return;
            }

            // It was closed or folded meanwhile, or it was dragged out of a strip and has gone back.
            FieldHelper.Clear(ref _focusNext);
            _focusesBack = true;
        }

        if (!_focusesBack)
        {
            return;
        }

        // The window that has it gives it the keyboard, with its next frame.
        if (FindBack() is { } last)
        {
            if (!IsHere(last))
            {
                return;
            }

            BringToFront(ground);
            _rows[layout.GroupOf(last)!.Id].FocusContent();
        }

        _focusesBack = false;

        // The pane that was used last, and without one the first that is there. One in a window that is minimized makes no frames.
        DockKey? FindBack()
        {
            foreach (var key in layout.Recent)
            {
                if (CanTakeOver(key))
                {
                    return key;
                }
            }

            foreach (var group in layout.Groups)
            {
                if (group.Selected is { } key && CanTakeOver(key))
                {
                    return key;
                }
            }

            return null;
        }

        bool CanTakeOver(DockKey key) => IsSeen(layout, key) && !IsMinimized(FindOpenWindow(layout.WindowOf(key)?.Id));

        bool IsHere(DockKey key) => layout.WindowOf(key)?.Id == ground.WindowId && _rows.TryGetValue(layout.GroupOf(key)!.Id, out var row) && ReferenceEquals(row.Parent, ground);
    }

    /// <summary>Gets whether the user sees a pane in a layout, except that its window can be minimized.</summary>
    private bool IsSeen(DockLayout layout, DockKey key) => layout.GroupOf(key) is { } group && group.Selected == key && layout.Find(key) is { IsClosed: false } && Find(key) is not null
        && (group.IsFolded ? GetPeeked(layout, PeekedNow) == key : !layout.IsCovered(key));

    private static bool IsMinimized(Window? window) => window is not null && (window.State & Hosting.WindowState.Hidden) != 0;

    /// <summary>A pane has other tools, or says for the first time which ones. Those of a tab that is not open are shown when it opens, so many tabs do not begin all again for each of them.</summary>
    internal void OnToolsChanged(Tab tab, Visual? tools)
    {
        if (tab.View is { } row && ReferenceEquals(row.OpenTab, tab) && row.EndPart is DockHead head && !ReferenceEquals(head.Tools, tools))
        {
            Version++;
        }
    }

    /// <summary>Makes the window of a pane the active one, when the user works with another one of the app. It takes nothing from other apps.</summary>
    private static void BringToFront(DockGround ground)
    {
        if (ground.SystemWindow is { IsActive: false } window && IsAppActive)
        {
            window.Activate();
        }
    }

    /// <summary>Gets whether the user works with a window of this app.</summary>
    private static bool IsAppActive
    {
        get
        {
            foreach (var window in Application.Current.SystemWindows)
            {
                if (window.IsActive)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Gives the keyboard to a pane with the next frame.</summary>
    private void FocusLater(DockKey key)
    {
        Restore(key);
        _focusNext = key;
        Version++;
    }

    /// <summary>Brings the window of a pane back when it is minimized. It makes no frame until then, so this cannot wait for one.</summary>
    private void Restore(DockKey key)
    {
        if (FindOpenWindow(Bind.Layout.Peek().WindowOf(key)?.Id) is { } window && IsMinimized(window) && (window.IsInner || IsAppActive))
        {
            window.State &= ~Hosting.WindowState.Hidden;
        }
    }

    /// <summary>Brings the tabs of a group into its row.</summary>
    /// <returns>The row with its content, or <see langword="null"/> when only the pane is in it that the pointer holds.</returns>
    internal TabView? Fill(DockGroup group, DockLayout layout, DockDrag? drag)
    {
        var count = 0;
        (int, double)? gap = null;
        var view = _rows.GetValueOrDefault(group.Id);
        foreach (var item in group.Items)
        {
            if (item.IsClosed || Find(item.Key) is not { } pane)
            {
                continue;
            }

            if (drag?.Has(item.Key) == true)
            {
                gap ??= (count, drag.RowWidth);
                continue;
            }

            view ??= CreateView(group.Id);
            var tab = GetTab(pane);
            (tab.IsPinned, tab.IsPreview) = (item.IsPinned, item.IsPreview);
            if (!ReferenceEquals(tab.View, view))
            {
                tab.View?.Remove(tab);
                view.Insert(count, tab);
            }
            else if (!ReferenceEquals(view.Tabs[count], tab) && !tab.IsDragged)
            {
                view.MoveTo(tab, count);
            }

            count++;
        }

        if (count == 0)
        {
            return null;
        }

        view!.Row.Gap = gap;
        var open = group.Selected is { } selected && Find(selected) is { } wanted && drag?.Has(selected) != true && wanted.Tab is { } wantedTab && ReferenceEquals(wantedTab.View, view)
            ? wantedTab
            : FindOpen(view, layout, group.Id);
        if (!ReferenceEquals(view.SelectedTab, open))
        {
            view.ChooseFromDock(open);
        }

        return view;
    }

    /// <summary>Finds the tab that is open in a row while a drag shows another one there: its own one, or without it the one that was used last.</summary>
    private Tab FindOpen(TabView view, DockLayout layout, int id)
    {
        if (FindGroup(Bind.Layout.Peek(), id)?.Selected is { } own && _panes.GetValueOrDefault(own)?.Tab is { } there && ReferenceEquals(there.View, view))
        {
            return there;
        }

        foreach (var key in layout.Recent)
        {
            if (_panes.GetValueOrDefault(key)?.Tab is { } tab && ReferenceEquals(tab.View, view))
            {
                return tab;
            }
        }

        return view.OpenTab ?? view.Tabs[0];
    }

    private TabView CreateView(int id)
    {
        TabView? made = null;
        var head = new DockHead(this, () => made?.OpenTab is { } tab ? _byTab.GetValueOrDefault(tab) : null);
        var view = made = new TabView { Dock = this, HasKeys = false, Padding = default, EndPart = head };
        view.FocusScope = FocusScope.Pane;
        view.Bind.CanMoveTabs.BindTo(new Computed<bool>(() => !IsLocked && Bind.Layout.CanWrite));
        var effects = view.GetEffects();
        effects.Bind.Animation.BindTo(new Computed<Motion>(() => head.Ground?.PaneMotion ?? Motion.None));
        effects.Bind.Transition.BindTo(new Computed<Transition>(() => view.IsAbove ? Transition.Fade : Transition.None));
        effects.Bind.Leaving.BindTo(new Computed<Motion>(() => ControlMotions.Close));
        effects.Bind.Frame.BindTo(new Computed<VisualFrame?>(() => DockGround.GetFrame(view)));
        view.SelectionChanged += (_, _) =>
        {
            if (CanChange && view.OpenTab is { } tab && _byTab.TryGetValue(tab, out var pane))
            {
                Layout = Bind.Layout.Peek().Activate(pane.Key);
            }
        };
        _rows.Add(id, view);
        return view;
    }

    private Tab GetTab(DockPane pane)
    {
        var tab = pane.GetTab(this);
        if (_byTab.TryAdd(tab, pane))
        {
            tab.GetEffects().Bind.Animation.BindTo(new Computed<Motion>(() => tab.IsDragged || tab.IsLifted ? Motion.None : tab.ControlMotions.Glide));

            // At its place the content lies on the plate of its group. It has one of its own only while it flies there.
            var page = tab.Page;
            page.GetEffects().Bind.Frame.BindTo(new Computed<VisualFrame?>(() => page.Scope is not { } scope ? null : new VisualFrame
            {
                Surface = new SceneFrame { Theme = scope.Theme, Radius = scope.Sizes.PlateRadius, Strength = 0, Relief = Relief.None, Small = new SceneFrame { Theme = scope.Theme, Radius = scope.Sizes.PlateRadius, Relief = Relief.Lit, Shadow = scope.Theme.FloatShadow } },
            }));
        }

        return tab;
    }

    /// <summary>Drops the panes that the layout does not have any more.</summary>
    private void ForgetGone(DockLayout layout)
    {
        foreach (var (key, pane) in _panes)
        {
            if (layout.GroupOf(key) is null && !IsInOtherLayout(key))
            {
                _panes.Remove(key);
                Forget(pane);
                if (pane is not null && Changed is not null)
                {
                    _gone[key] = pane;
                }
            }
        }
    }

    private void Forget(DockPane? pane)
    {
        if (pane is not null)
        {
            _icons.Remove(pane);
        }

        if (pane?.Tab is { } tab)
        {
            tab.View?.Remove(tab);
            _byTab.Remove(tab);
        }
    }

    private DockPane? FindRecent(bool documentsOnly)
    {
        var layout = Layout;
        _ = Version;
        foreach (var key in layout.Recent)
        {
            if (layout.Find(key) is { IsClosed: false } && Find(key) is { } pane && (!documentsOnly || pane.IsDocument))
            {
                return pane;
            }
        }

        if (!documentsOnly)
        {
            return null;
        }

        // At the start nobody has used one, and the user sees the first one.
        foreach (var group in DockLayout.GroupsOf(layout.Documents))
        {
            if (group.Selected is { } selected && Find(selected) is { IsDocument: true } first)
            {
                return first;
            }
        }

        return null;
    }

    private static DockGroup? FindGroup(DockLayout layout, int id)
    {
        foreach (var group in layout.Groups)
        {
            if (group.Id == id)
            {
                return group;
            }
        }

        return null;
    }
}
