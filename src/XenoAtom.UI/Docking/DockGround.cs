// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Docking;

/// <summary>
/// The place with the groups of one window: the documents and the tools at the four sides of the main one, or what another window has. Each finds by itself what belongs to it, because a window
/// that is minimized has no frames.
/// </summary>
internal sealed partial class DockGround : Visual
{
    // So much more than the seam takes the pointer, at each side.
    private const double Reach = 3;

    private readonly DockView _view;
    private readonly List<(SplitterHandle Handle, DockSeamPlace Place)> _seams = [];

    // Where all is now, and where it would be without the drag. The pointer finds its places in the second one, so nothing runs away from it.
    private readonly DockArranger _shown;
    private readonly DockArranger _base;

    private readonly DockMark _room;
    private readonly DockMark _roomTab;
    private readonly DockSigns _signs = new();

    // The title of a window of its own. The rows of tabs at its upper edge lie on it.
    private readonly TitleBar? _title;

    private DockUpdate? _update;
    private SizeF64 _size;

    // The layout with the last move of a seam, until the next frame.
    private DockLayout? _seamLayout;

    // Where groups can be: beside the strips of the layout, and beside those that come and go with a drag.
    private RectF64 _area;
    private RectF64 _shownArea;

    // The layout with the seams that the user sees.
    private DockLayout _arranged = DockLayout.Empty;

    /// <param name="view">The view.</param>
    /// <param name="windowId">Which window of the layout it is, or <see langword="null"/> for the main one.</param>
    public DockGround(DockView view, string? windowId)
    {
        (_view, WindowId) = (view, windowId);
        (_shown, _base) = (new DockArranger(view), new DockArranger(view));

        // On a light ground the same part of the color is hardly seen.
        _room = new DockMark(mode => !IsRoomEmpty ? 0 : mode == ThemeMode.Light ? .1 : .035, () => ControlMotions.Room);
        _roomTab = new DockMark(mode => !IsRoomEmpty ? .4 : mode == ThemeMode.Light ? .24 : .1, () => ControlMotions.Room);
        _peekSeam = new DockSeamPlace(this);
        _peekHandle = new SplitterHandle(this, _peekSeam);
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        _title = windowId is null ? null : new TitleBar { Title = "" };
        AddDropTarget();
    }

    /// <summary>Gets which window of the layout it is, or <see langword="null"/> for the main one.</summary>
    public string? WindowId { get; }

    /// <summary>Gets the view.</summary>
    public DockView View => _view;

    /// <summary>Gets whether its window floats inside of the main one.</summary>
    public bool IsInside => WindowId is not null && Window is { IsInner: true };

    /// <summary>Gets the groups that are seen, and their places.</summary>
    public DockArranger Seen => _shown;

    /// <summary>Gets how the groups go to their next places.</summary>
    [Bindable]
    public partial Motion PaneMotion { get; private set; }

    // Whether the pane lands in a room of its own. Among others its tab is the news, and their content stays as it is.
    [Bindable]
    private partial bool IsRoomEmpty { get; set; }

    // The group into which the last pane was dropped. It is above the others, because the pane flies over them.
    [Bindable(Kind = PropertyKind.Picture)]
    private partial TabView? Landing { get; set; }

    /// <summary>Gets the area with the groups, between the strips, without what a drag shows.</summary>
    public RectF64 Area => _area;

    /// <summary>Gets where the groups can be in the window, with what a drag shows.</summary>
    public RectF64 GetShownArea()
    {
        var (origin, area) = (GetPositionInWindow(), _shownArea);
        area = IsRightToLeft ? RectF64.FromSize(_size.Width - area.Right, area.Top, area.Width, area.Height) : area;
        return area.Offset(new SizeF64(origin.X, origin.Y));
    }

    /// <summary>The user has moved a seam.</summary>
    public void MoveSeam(in DockSeam seam, double length)
    {
        // More than one move can come before the next frame, and each says the whole length. When something else has changed the layout, the seam waits for its frame.
        var layout = _view.Bind.Layout.Peek();
        if (_view.CanChange && (ReferenceEquals(layout, _arranged) || ReferenceEquals(layout, _seamLayout)))
        {
            _view.Layout = _shown.Move(_arranged, seam, length);
            _seamLayout = _view.Bind.Layout.Peek();
        }
    }

    /// <summary>Lets go of a row that is in another window next.</summary>
    public void Release(TabView row) => RemoveChild(row);

    /// <summary>Gives the keyboard to a group from this frame on.</summary>
    public void Focus(TabView row)
    {
        Landing = row;
        row.FocusContent();
    }

    /// <inheritdoc/>
    private protected override void OnUsed(Visual source) => _view.OnPaneUsed(source);

    /// <inheritdoc/>
    internal override void StartBuild(Window window)
    {
        _update = new DockUpdate(this, Update);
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
    protected override SizeHints OnMeasure(MeasureContext context) => DockView.Hints;

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var (layout, shown, bounds, scale) = (_view.Layout, _view.Shown, context.Bounds, SystemWindow!.Scale);
        _ = Children;
        _view.ReadPanes();
        var seam = context.Round(TimbreSplitterHandle.Seam);

        // The hand is at a seam, or at the edge of the window: then all follows at once.
        PaneMotion = bounds.Size == _size && _seamLayout is null && ControlMotions.Room is var room && room != Motion.None ? room with { HasFirstStep = true } : Motion.None;
        (_size, _seamLayout, _arranged) = (bounds.Size, null, layout);
        (_area, _shownArea) = WindowId is null ? _view.GetAreas(context) : (bounds, bounds);
        Divide(_base, layout, _area, seam, scale);
        Divide(_shown, shown, _shownArea, seam, scale);
        if (_view.EmptyContent is { } empty && ReferenceEquals(empty.Parent, this))
        {
            context.Arrange(empty, _shown.Documents, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        var (ends, lifted) = (ArrangeTitle(context), _view.Lifted);
        foreach (var (group, place) in _shown.Groups)
        {
            if (_view.FindRow(group.Id) is { } row && ReferenceEquals(row.Parent, this))
            {
                row.IsInTitle = _title is not null && place.Top <= bounds.Top;
                row.RowInsets = row.IsInTitle ? new InsetsF64(place.Left <= bounds.Left ? ends.Left : 0, 0, place.Right >= bounds.Right ? ends.Right : 0, 0) : default;

                // The window can get another size during a drag, so the width comes from the layout without what the drag shows.
                var before = _base.FindPlace(group.Id) is { } old && lifted?.Rows.GetValueOrDefault(group.Id) is { } known ? (Room: Math.Max(0, old.Width - known.Rest), known.Tabs) : ((double Room, Dictionary<Visual, double> Tabs)?)null;
                (row.Row.WidthBefore, row.Row.WidthsBefore) = (before?.Room, before?.Tabs);
                context.Arrange(row, place, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
                lifted?.Rows.TryAdd(group.Id, new DockRowPlace(row.RowInsets.Left, row.Size.Width - row.Row.Size.Width, []));
            }
        }

        if (lifted is not null && ReferenceEquals(lifted.Ground, this))
        {
            ArrangeRoom(context, lifted);
        }

        ArrangePeek(context, layout);
        for (var i = 0; i < _seams.Count; i++)
        {
            var (handle, place) = _seams[i];
            if (i < _shown.Seams.Count && _view.Drag is null)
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

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        // The seams are gaps through which the chassis is seen.
        context.Fill(context.Bounds, ThemeColor.Chassis);
        var (landing, above) = (Landing, _peekView);
        foreach (var child in Children)
        {
            if (!ReferenceEquals(child, landing) && !ReferenceEquals(child, above) && !ReferenceEquals(child, _peekHandle))
            {
                context.Draw(child);
            }
        }

        Draw(context, ReferenceEquals(landing, above) ? null : landing);
        Draw(context, above);
        Draw(context, _peekHandle);

        void Draw(DrawContext context, Visual? child)
        {
            if (child is not null && ReferenceEquals(child.Parent, this))
            {
                context.Draw(child);
            }
        }
    }

    /// <summary>Gets where a tab is in the window, as it is laid out.</summary>
    public PointF64? GetTabCorner(Tab tab) => ReferenceEquals(tab.SystemWindow, SystemWindow) && tab.Bind.Size.Peek().Width > 0 ? tab.GetPositionInWindow() : null;

    /// <summary>Gives the title its place above the groups.</summary>
    /// <returns>What its buttons take at both ends.</returns>
    private (double Left, double Right) ArrangeTitle(ArrangeContext context)
    {
        if (_title is not { } title)
        {
            return default;
        }

        var (bounds, hints, system) = (context.Bounds, context.Measure(title, LayoutConstraints.Unbounded), title.SystemButtons);

        // It is no higher than the tabs, so that its buttons are in one line with them. The system has a height of its own for its buttons.
        context.Arrange(title, new RectF64(0, 0, bounds.Width, system.Height > 0 ? hints.Natural.Height : TimbreTab.GetLeastHeight(context.Sizes)), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);

        // Without a text only its buttons need room, and a little that stays free to take the window there.
        var (left, right) = (0d, hints.Min.Width);
        if (system.Width > 0)
        {
            // They stay on their side also when the text runs from right to left.
            var isLeft = system.Center.X < bounds.Width / 2;
            var room = isLeft ? system.Right : bounds.Width - system.Left;
            (left, right) = isLeft != IsRightToLeft ? (room, 0d) : (0d, room);
        }

        return (left, right);
    }

    /// <summary>Gives out the room to what this window has of a layout.</summary>
    private void Divide(DockArranger arranger, DockLayout layout, RectF64 bounds, double seam, double scale)
    {
        if (WindowId is null)
        {
            arranger.Arrange(layout, bounds, seam, scale);
        }
        else
        {
            arranger.Arrange(layout.FindWindow(WindowId)?.Content, bounds, seam, scale);
        }
    }

    private static void ArrangeHandle(ArrangeContext context, SplitterHandle handle, RectF64 line, bool isUpright)
    {
        var reach = context.Round(Reach);
        context.Arrange(handle, isUpright ? new RectF64(line.Left - reach, line.Top, line.Right + reach, line.Bottom) : new RectF64(line.Left, line.Top - reach, line.Right, line.Bottom + reach), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    /// <summary>Decides which groups are there, and which tabs are in them.</summary>
    private void Update()
    {
        var (layout, wanted, empty) = (_view.Shown, _view.PeekedKey, _view.EmptyContent);
        _view.ReadPanes();
        using var untracked = Run.Untracked();
        var drag = _view.Lifted;
        Divide(_shown, layout, new RectF64(0, 0, 4096, 4096), 0, 1);
        _view.PrepareRows(layout);

        var children = new List<Visual>();
        if (_title is not null)
        {
            children.Add(_title);
        }

        if (WindowId is null && _shown.IsEmpty && empty is not null)
        {
            children.Add(empty);
        }

        foreach (var (group, _) in _shown.Groups)
        {
            Add(_view.Fill(group, layout, drag));
        }

        var peekView = WindowId is null && _view.GetPeeked(layout, wanted) is { } key ? _view.Fill(layout.GroupOf(key)!, layout, null) : null;
        if (peekView is not null)
        {
            Add(peekView);
            children.Add(_peekHandle);
        }

        (_peekComes, _peekView) = (peekView is not null && !ReferenceEquals(peekView, _peekView), peekView);
        if (drag is not null && ReferenceEquals(drag.Ground, this))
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

        SetChildren(CollectionsMarshal.AsSpan(children));

        // One that has left fades as the sheet that it was, so it hears of this after it has gone.
        _view.EndUpdate(this, layout);

        void Add(TabView? row)
        {
            if (row is null)
            {
                return;
            }

            if (row.Parent is DockGround other && !ReferenceEquals(other, this))
            {
                other.Release(row);
            }

            (row.EndPart as DockHead)!.Ground = this;
            children.Add(row);
        }
    }
}
