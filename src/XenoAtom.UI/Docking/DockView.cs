// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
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
    // So much more than the seam takes the pointer, at each side.
    private const double Reach = 3;

    private static readonly SizeF64 s_minGroup = new(120, 84);

    private readonly Func<DockKey, DockPane?> _create;

    // What the app has said of each name. Without a pane it is not there now.
    private readonly Dictionary<DockKey, DockPane?> _panes = [];
    private readonly Dictionary<Tab, DockPane> _byTab = [];

    // The groups that were seen, by their number in the layout.
    private readonly Dictionary<int, TabView> _views = [];
    private readonly List<(SplitterHandle Handle, DockSeamPlace Place)> _seams = [];

    // Where all is now, and where it would be without the drag. The pointer finds its places in the second one, so nothing runs away from it.
    private readonly DockArranger _shown;
    private readonly DockArranger _base;

    private readonly DockMark _room;
    private readonly DockMark _roomTab;
    private readonly DockSigns _signs;

    private UpdateRun? _update;
    private DockKey? _focusNext;
    private bool _focusesBack;
    private SizeF64 _size;

    // The place of the layout, between the strips.
    private RectF64 _area;
    private bool _isSeamMoved;

    // What has the keyboard now, or had it last in this view.
    private Visual? _lastInPeek;

    // What the code of the app says.
    private DockLayout? _first;

    // The layout of which the app has heard.
    private DockLayout? _told;

    // Those that the layout does not have any more, until the app has heard of it.
    private readonly Dictionary<DockKey, DockPane> _gone = [];

    // The layout with the seams that the user sees.
    private DockLayout _arranged = DockLayout.Empty;

    /// <summary>Initializes a new instance of the <see cref="DockView"/> class.</summary>
    /// <param name="create">Says what a pane is, once for each name that the layout has. It returns <see langword="null"/> for one that is not there now, whose place is kept. See <see cref="Refresh"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="create"/> is <see langword="null"/>.</exception>
    public DockView(Func<DockKey, DockPane?> create)
    {
        ArgumentNullException.ThrowIfNull(create);
        _create = create;
        (_shown, _base) = (new DockArranger(this), new DockArranger(this));

        // On a light ground the same part of the color is hardly seen.
        _room = new DockMark(this, mode => !IsRoomEmpty ? 0 : mode == ThemeMode.Light ? .1 : .035);
        _roomTab = new DockMark(this, mode => !IsRoomEmpty ? .4 : mode == ThemeMode.Light ? .24 : .1);
        _signs = new DockSigns();
        (_left, _right) = (new DockStrip(this), new DockStrip(this));
        _peekSeam = new DockSeamPlace(this);
        _peekHandle = new SplitterHandle(this, _peekSeam);
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        AddDropTarget();
        AddCommands();
        this.Watch(() => Layout, OnLayoutChanged);
        this.Watch(() => ActivePane is { WantsAttention: true } pane ? pane : null, static pane => pane?.WantsAttention = false);
    }

    /// <summary>Gets or sets where everything is. When it follows a function, only the app changes it.</summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    /// <remarks>When a pane goes that has the keyboard, its neighbor gets it and is the active one from then on.</remarks>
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

    // Whether the pane lands in a room of its own. Among others its tab is the news, and their content stays as it is.
    [Bindable]
    private partial bool IsRoomEmpty { get; set; }

    // The group into which the last pane was dropped. It is above the others, because the pane flies over them.
    [Bindable(Kind = PropertyKind.Picture)]
    private partial TabView? Landing { get; set; }

    // How the groups go to their next places.
    [Bindable]
    private partial Motion PaneMotion { get; set; }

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
    public void Show(DockItem item, DockPlace place)
    {
        VerifyAccess();
        Layout = Bind.Layout.Peek().Show(item, place);
        FocusLater(item.Key);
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
        if (CanChange && _byTab.TryGetValue(tab, out var pane))
        {
            using var untracked = Run.Untracked();
            var index = view.IndexOf(tab);
            var place = index + 1 < view.Tabs.Count ? DockPlace.Before(_byTab[view.Tabs[index + 1]].Key) : index > 0 ? DockPlace.With(_byTab[view.Tabs[index - 1]].Key) : (DockPlace?)null;
            if (place is { } next)
            {
                Change(Bind.Layout.Peek().Move(pane.Key, next));
            }
        }

        // The rules can want another order, such as pinned tabs first.
        Version++;
    }

    /// <summary>The user has moved a seam.</summary>
    internal void MoveSeam(in DockSeam seam, double length)
    {
        // More than one move can come before the next frame, and each says the whole length.
        if (CanChange && (_isSeamMoved || ReferenceEquals(Bind.Layout.Peek(), _arranged)))
        {
            _isSeamMoved = true;
            Layout = _shown.Move(_arranged, seam, length);
        }
    }

    /// <inheritdoc/>
    private protected override void OnUsed(Visual source)
    {
        // The wheel also scrolls what is not active.
        if (source is ScrollViewer || !CanChange || Bind.Previewed.Peek() is not null)
        {
            return;
        }

        if (Bind.Peeked.Peek() is not null && _peekView is { } above && !above.IsSelfOrAround(source) && !_peekHandle.IsSelfOrAround(source) && !_left.IsSelfOrAround(source) && !_right.IsSelfOrAround(source))
        {
            // The strips know themselves what their icons do.
            Peeked = null;
        }

        foreach (var view in _views.Values)
        {
            if (view.IsSelfOrAround(source) && view.Bind.SelectedTab.Peek() is { } tab && _byTab.TryGetValue(tab, out var pane))
            {
                Layout = Bind.Layout.Peek().Activate(pane.Key);
                return;
            }
        }
    }

    /// <inheritdoc/>
    internal override void OnFocusLeft(Visual? next)
    {
        if (next is not null && Bind.Peeked.Peek() is not null && _peekView is { Window: not null } above && !Window.IsInPlace(above, next) && Window.IsInPlace(above, _lastInPeek))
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
        _update = new UpdateRun(this);
        window.Queue.Enqueue(_update);
    }

    /// <inheritdoc/>
    internal override void EndBuild()
    {
        _update?.Dispose();
        _update = null;
    }

    /// <inheritdoc/>
    internal override IEnumerable<Run> GetRuns() => _update is null ? base.GetRuns() : base.GetRuns().Prepend(_update);

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        // It has no size of its own: the layout divides what there is.
        var least = s_minGroup;
        return new SizeHints { Min = least, Natural = new SizeF64(960, 640), Max = new SizeF64(double.PositiveInfinity, double.PositiveInfinity), GrowX = 1, GrowY = 1, ShrinkX = 1, ShrinkY = 1 };
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var (layout, shown, bounds, scale) = (Layout, Shown, context.Bounds, SystemWindow!.Scale);
        _ = Children;
        _ = Version;
        _ = Peeked;
        var seam = context.Round(TimbreSplitterHandle.Seam);
        var strip = DockStrip.GetWidth(context);
        var (left, right) = (ReferenceEquals(_left.Parent, this) ? strip : 0, ReferenceEquals(_right.Parent, this) ? strip : 0);
        _area = new RectF64(left, 0, Math.Max(left, bounds.Width - right), bounds.Height);
        if (left > 0)
        {
            context.Arrange(_left, new RectF64(0, 0, left, bounds.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        if (right > 0)
        {
            context.Arrange(_right, new RectF64(bounds.Width - right, 0, bounds.Width, bounds.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        _base.Arrange(layout, _area, seam, scale);
        _shown.Arrange(shown, _area, seam, scale);
        if (EmptyContent is { } empty && ReferenceEquals(empty.Parent, this))
        {
            context.Arrange(empty, _shown.Documents, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        // The hand is at a seam, or at the edge of the window: then all follows at once.
        PaneMotion = bounds.Size == _size && !_isSeamMoved && ControlMotions.Room is var room && room != Motion.None ? room with { HasFirstStep = true } : Motion.None;
        (_size, _isSeamMoved, _arranged) = (bounds.Size, false, layout);
        foreach (var (group, place) in _shown.Groups)
        {
            if (_views.TryGetValue(group.Id, out var view) && ReferenceEquals(view.Parent, this))
            {
                context.Arrange(view, place, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            }
        }

        if (_drag is { IsLifted: true } drag)
        {
            ArrangeRoom(context, drag);
        }

        ArrangePeek(context, layout);
        for (var i = 0; i < _seams.Count; i++)
        {
            var (handle, place) = _seams[i];
            if (i < _shown.Seams.Count && _drag is null)
            {
                var next = _shown.Seams[i];
                place.Set(next);
                ArrangeHandle(context, handle, next.Bounds, next.IsVertical);
            }
            else
            {
                place.Set(null);
                context.Arrange(handle, default);
            }
        }
    }

    private static void ArrangeHandle(ArrangeContext context, SplitterHandle handle, RectF64 line, bool isUpright)
    {
        var reach = context.Round(Reach);
        context.Arrange(handle, isUpright ? new RectF64(line.Left - reach, line.Top, line.Right + reach, line.Bottom) : new RectF64(line.Left, line.Top - reach, line.Right, line.Bottom + reach), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        // The seams are gaps through which the chassis is seen.
        context.Fill(context.Bounds, ThemeColor.Chassis);
        var (landing, above) = (Landing, _peekView);
        foreach (var child in Children)
        {
            if (!ReferenceEquals(child, landing) && !ReferenceEquals(child, above) && !ReferenceEquals(child, _peekHandle) && child is not DockStrip)
            {
                context.Draw(child);
            }
        }

        // A folded tool comes out from below its strip.
        Draw(context, ReferenceEquals(landing, above) ? null : landing);
        Draw(context, above);
        Draw(context, _peekHandle);
        Draw(context, _left);
        Draw(context, _right);

        void Draw(DrawContext context, Visual? child)
        {
            if (child is not null && ReferenceEquals(child.Parent, this))
            {
                context.Draw(child);
            }
        }
    }

    private DockLayout Shown => Previewed ?? Layout;

    /// <summary>Decides which groups are there, and which tabs are in them.</summary>
    private void Update()
    {
        var (layout, strips, above, empty) = (Shown, Strips, Peeked, EmptyContent);
        _ = Version;
        _first ??= layout;
        using var untracked = Run.Untracked();
        var drag = _drag is { IsLifted: true } held ? held : null;
        _shown.Arrange(layout, new RectF64(0, 0, 4096, 4096), 0, 1);

        KeepViews(layout);

        // Those that go somewhere else leave first, because a tab is in one row only.
        foreach (var (id, view) in _views)
        {
            var group = FindGroup(layout, id);
            for (var i = view.Tabs.Count - 1; i >= 0; i--)
            {
                var pane = _byTab[view.Tabs[i]];
                if (drag?.Has(pane.Key) == true || group is null || group.IndexOf(pane.Key) is not (>= 0 and var index) || group.Items[index].IsClosed || !ReferenceEquals(Find(pane.Key), pane))
                {
                    view.Remove(view.Tabs[i]);
                }
            }

            if (group is null)
            {
                _views.Remove(id);
            }
        }

        var children = new List<Visual>();
        var peeked = drag is null && above is { } wanted && layout.GroupOf(wanted) is { IsFolded: true } folded && folded.Items[folded.IndexOf(wanted)] is { IsClosed: false } && Find(wanted) is not null ? wanted : (DockKey?)null;
        UpdateStrips(layout, strips, peeked, children);
        if (_shown.IsEmpty && empty is not null)
        {
            children.Add(empty);
        }

        foreach (var (group, _) in _shown.Groups)
        {
            if (Fill(group, layout, drag) is { } view)
            {
                children.Add(view);
            }
        }

        var peekView = peeked is { } key ? Fill(layout.GroupOf(key)!, layout, null) : null;
        if (peekView is not null)
        {
            children.Add(peekView);
            children.Add(_peekHandle);
        }

        (_peekComes, _peekView) = (peekView is not null && !ReferenceEquals(peekView, _peekView), peekView);
        if (drag is not null)
        {
            children.Add(_room);
            children.Add(_roomTab);
            children.Add(_signs);
        }

        while (_seams.Count < _shown.Seams.Count)
        {
            var place = new DockSeamPlace(this);
            _seams.Add((new SplitterHandle(this, place), place));
        }

        foreach (var (handle, _) in _seams)
        {
            children.Add(handle);
        }

        SetChildren(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(children));

        // One that has left fades as the sheet that it was, so it hears of this after it has gone.
        foreach (var view in _views.Values)
        {
            view.IsAbove = ReferenceEquals(view, _peekView);
            (view.EndPart as DockHead)?.Show(view.OpenTab is { } tab && _byTab.TryGetValue(tab, out var pane) ? pane.Tools : null, view.IsAbove);
        }

        ForgetGone(layout);
        if (drag is null)
        {
            MoveFocus(layout);
        }
    }

    /// <summary>
    /// Another layout, such as a named one or one from a file, has groups of its own. One that has the open pane of a group that was seen goes on with its row, so it moves to its next place and
    /// is not made again.
    /// </summary>
    private void KeepViews(DockLayout layout)
    {
        foreach (var (group, _) in _shown.Groups)
        {
            if (_views.ContainsKey(group.Id))
            {
                continue;
            }

            foreach (var (id, view) in _views)
            {
                if (view.OpenTab is { } tab && _byTab.TryGetValue(tab, out var pane) && group.IndexOf(pane.Key) >= 0 && FindGroup(layout, id) is null)
                {
                    _views.Remove(id);
                    _views.Add(group.Id, view);
                    break;
                }
            }
        }
    }

    /// <summary>Gives the keyboard to the pane that should have it from this frame on.</summary>
    private void MoveFocus(DockLayout layout)
    {
        if (_focusNext is { } next)
        {
            _focusNext = null;
            if (FindSeen(next) is { } view)
            {
                Landing = view;
                view.FocusContent();
                return;
            }

            // It was closed or folded meanwhile, or it was dragged out of a strip and has gone back.
            _focusesBack = true;
        }

        if (!_focusesBack)
        {
            return;
        }

        _focusesBack = false;
        foreach (var key in layout.Recent)
        {
            if (FindSeen(key) is { } view)
            {
                view.FocusContent();
                return;
            }
        }

        TabView? FindSeen(DockKey key) => layout.GroupOf(key) is { } group && group.Selected == key && _views.TryGetValue(group.Id, out var view) && ReferenceEquals(view.Parent, this) ? view : null;
    }

    /// <summary>Looks again at what the panes say of themselves, with the next frame.</summary>
    internal void UpdateLater() => Version++;

    /// <summary>Gives the keyboard to a pane with the next frame.</summary>
    private void FocusLater(DockKey key)
    {
        _focusNext = key;
        Version++;
    }

    /// <summary>Brings the tabs of a group into its row.</summary>
    /// <returns>The row with its content, or <see langword="null"/> when only the pane is in it that the pointer holds.</returns>
    private TabView? Fill(DockGroup group, DockLayout layout, DockDrag? drag)
    {
        var count = 0;
        (int, double)? gap = null;
        var view = _views.GetValueOrDefault(group.Id);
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
            else if (view.IndexOf(tab) != count && !tab.IsDragged)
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
            : FindOpen(view, layout);
        if (!ReferenceEquals(view.SelectedTab, open))
        {
            view.ChooseFromDock(open);
        }

        return view;
    }

    /// <summary>Finds the tab that opens in a row whose own one is away: the one that was used last.</summary>
    private Tab FindOpen(TabView view, DockLayout layout)
    {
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
        var view = made = new TabView { Dock = this, HasKeys = false, Padding = default, EndPart = new DockHead(this, () => made?.OpenTab is { } tab ? _byTab.GetValueOrDefault(tab) : null) };
        view.FocusScope = FocusScope.Pane;
        view.Bind.CanMoveTabs.BindTo(new Computed<bool>(() => !IsLocked && Bind.Layout.CanWrite));
        var effects = view.GetEffects();
        effects.Bind.Animation.BindTo(Bind.PaneMotion);
        effects.Bind.Transition.BindTo(new Computed<Transition>(() => view.IsAbove ? Transition.Fade : Transition.None));
        effects.Bind.Leaving.BindTo(new Computed<Motion>(() => ControlMotions.Close));
        effects.Bind.Frame.BindTo(new Computed<VisualFrame?>(() => GetFrame(view)));
        view.SelectionChanged += (_, _) =>
        {
            if (CanChange && view.OpenTab is { } tab && _byTab.TryGetValue(tab, out var pane))
            {
                Layout = Bind.Layout.Peek().Activate(pane.Key);
            }
        };
        _views.Add(id, view);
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
            if (layout.GroupOf(key) is null && _drag?.Has(key) != true && !IsInOtherLayout(key))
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

    /// <summary>Decides what is in the view. It is the first phase, so the others see the tree as it is at the end of the frame.</summary>
    private sealed class UpdateRun(DockView view) : Run, IVisualRun
    {
        public Visual Visual => view;

        public override int Order => Phase.Build.GetOrder(view.Depth);

        public override string ToString() => $"Panes of {view}";

        protected override void Execute()
        {
            try
            {
                view.Update();
            }
            catch (Exception exception) when (FailedParts.TryShow(view, exception))
            {
            }
        }

        protected override void OnInvalidated(in RunInvalidation invalidation) => view.SystemWindow?.Queue.Enqueue(this, invalidation);
    }
}
