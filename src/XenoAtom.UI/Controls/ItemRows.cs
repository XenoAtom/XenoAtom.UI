// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Runtime.InteropServices;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>
/// The content of the scroll viewer in a list. It is as high as all items together, and has rows only for those that can be seen and for half a viewport around. A row that is
/// scrolled away gets the next item.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Update"/> runs in the first phase of a frame. It takes the changes of the items, finds what can be seen from where the user is and where the scroll goes to, and gives
/// the rows their items. The heights are known only when the rows are measured. When they are lower than expected, more rows are necessary, and it runs again in the same frame.
/// </para>
/// <para>
/// The first row that the user sees keeps its place while something changes above it: a height that was not known, an item that comes or goes. At the very start of the list new items
/// push the others down, because somebody who looks there wants to see them.
/// </para>
/// </remarks>
internal sealed partial class ItemRows : Visual
{
    // What is recorded before and after the viewport, in viewports.
    private const double Around = .5;

    // How far rows are made ahead of a scroll that is on its way, in viewports. Behind this, the place moves on before anybody sees the row.
    private const double Ahead = 2;

    // From how many changes on nobody can see what goes where.
    private const int MostGlides = 8;

    // Some rows wait for the next scroll, so that nothing is made then.
    private const int MostSpare = 32;

    // How many headers get their height before anybody has seen them.
    private const int MostToldHeaders = 1000;

    private readonly ItemsView _owner;

    // The rows in the order of the items, and those without one, which are hidden.
    private readonly List<ItemRow> _rows = [];
    private readonly List<ItemRow> _spare = [];
    private readonly List<ItemRow> _free = [];
    private readonly List<ItemRow> _next = [];

    // Rows whose item has gone while somebody works in them. They are hidden until the window has taken the keyboard and the pointer away, which can run code of the app.
    private readonly List<ItemRow> _leaving = [];

    // The heights for the width of the last layout, and for another one that was asked for: a scroll viewer asks for the size with and without a bar.
    private WidthHeights _heights;
    private WidthHeights _others;
    private double _scale = 1;
    private ThemeSizes? _sizes;
    private int _look;
    private int _fixedHeight;
    private int _headerHeight;

    // Whether there can be headers whose height nobody has told the lists of heights.
    private bool _hasNewHeaders;
    private TileSettings _tiles;
    private RealizeRun? _run;

    // What keeps its place on the screen: an item, and where its top was in the content. After the last item it is the end. The user can scroll meanwhile.
    private (int Index, double Top)? _anchor;
    private bool _isAnchorAtEnd;

    // In a list of tiles, the item that has kept its place the last time, and the offset then. Without it, each new width would take the first one of its line, and the list would go to its start
    // while somebody drags the edge of the window.
    private (int Index, double Offset)? _kept;

    // Where the list was going when this was its end, or NaN.
    private double _endTarget = double.NaN;

    // How many items have come, gone or moved since the user has seen the rows, or -1 when nothing glides.
    private int _changes = -1;

    // The header of the group that is seen at the top, or -1.
    private int _header = -1;

    // The items that have got a row in the last update, without those that are held far away.
    private (int First, int Last) _made;

    // Whether the rows can have another order than the children.
    private bool _isOrderOld;

    // Whether a row has got another height since the rows were found.
    private bool _hasOtherHeights;

    // The largest offset for which the rows were found, when the app wants to go further, and otherwise infinity.
    private double _cutAt = double.PositiveInfinity;

    // Where somebody wants to go, until the list is there. The offset is the one to which it goes, or NaN until the rows there are found.
    private (int Index, Motion Motion, double Offset)? _way;

    // Whether the item gets to the top of the viewport, and not only into it.
    private bool _goesToTop;

    private SelectionFrame? _frame;

    // The room for what somebody drags over the list, and the slot in it.
    private RowRoom? _room;
    private RowSlot? _slot;

    // The rows that have landed just now. The slot stays behind them for a moment, so that somebody finds them again.
    [Bindable]
    private partial (int First, int Count)? Landed { get; set; }

    private UITimer? _marking;

    // How long rows that have landed are marked.
    private static readonly TimeSpan s_markTime = TimeSpan.FromSeconds(.9);

    // How long the rows take to the places that they get with the next update, when a drag has moved them.
    private Motion? _wayOfDrop;

    // Ends the way after the layout, when the list is there.
    private Run? _arrival;

    public ItemRows(ItemsView owner)
    {
        _owner = owner;
        (_heights, _others) = (new WidthHeights(owner.CreateLayout()), new WidthHeights(owner.CreateLayout()));
        HorizontalAlignment = HorizontalAlignment.Stretch;
    }

    /// <summary>Gets the number of items for which there is room.</summary>
    public int Count => _heights.Items.Count;

    /// <summary>Gets the rows that have an item, in the order of these.</summary>
    public ReadOnlySpan<ItemRow> Rows => CollectionsMarshal.AsSpan(_rows);

    /// <summary>A run that calls this runs again when other rows are there.</summary>
    public void Track() => _ = Version;

    /// <summary>Gets or sets the rectangle that somebody draws over the rows, or <see langword="null"/>.</summary>
    public SelectionFrame? Frame
    {
        get => _frame;
        set
        {
            if (_frame is { } old)
            {
                RemoveChild(old);
            }

            _frame = value;
            if (value is not null)
            {
                AddChild(value);
            }
        }
    }

    /// <summary>Lets the rows make room, so that somebody sees where what is dragged lands.</summary>
    /// <param name="index">The row before which it lands, or the number of rows.</param>
    /// <param name="lifted">The rows of this list that are dragged, in their order, or <see langword="null"/>. They leave their places and are in the room.</param>
    /// <param name="size">How many rows come, and how high one of them is, or 0 when nobody knows.</param>
    public void MakeRoom(int index, List<int>? lifted, (int Count, double Height) size)
    {
        // So many rows are seen in the room. More would push away what is around it.
        const int MostRows = 3;
        var height = 0d;
        if (GetTaken(lifted) > Viewer.Bind.Viewport.Peek().Height)
        {
            // The rows that come in their places would be too many to make.
            lifted = null;
        }

        for (var i = 0; i < (HasSides ? 1 : Math.Min(lifted?.Count ?? size.Count, MostRows)); i++)
        {
            height += lifted is not null || HasSides ? GetPlace(lifted?[i] ?? 0).Height : size.Height > 0 ? size.Height : Count > 0 ? GetPlace(Math.Min(index, Count - 1)).Height : Scope!.Sizes.Row;
        }

        for (var i = 0; i < lifted?.Count; i++)
        {
            // Each of them has its place in the room.
            height = Math.Max(height, GetPlace(lifted[i]).Height);
        }

        var room = new RowRoom(index, Math.Round(height * _scale) / _scale, lifted);
        if (_room is { } last && last.IsSame(room))
        {
            return;
        }

        KeepPlacesForDrop();
        (_room, Landed) = (room, null);
        if (lifted is not null)
        {
            // Those that come in their places need rows.
            Invalidate();
        }

        OpenSlot();
    }

    /// <summary>Gets how high the room is that some rows leave free.</summary>
    private double GetTaken(List<int>? lifted)
    {
        var taken = 0d;
        for (var i = 0; i < lifted?.Count; i += HasSides ? _heights.Items.GetLine(0).Last + 1 : 1)
        {
            taken += GetPlace(lifted[i]).Height;
        }

        return taken;
    }

    /// <summary>The items have changed while the room is open. It stays where it is until the next move of the pointer, but not behind the last row.</summary>
    /// <param name="lifted">Where the rows of this list are that are dragged, or <see langword="null"/>.</param>
    public void KeepRoom(List<int>? lifted)
    {
        if (_room is not { } room)
        {
            return;
        }

        if (lifted is { Count: 0 } || (lifted is null && room.Lifted is not null))
        {
            // Nothing is left that could land.
            FieldHelper.Clear(ref _room);
            _slot!.IsOpen = false;
        }
        else
        {
            _room = room with { Index = Math.Min(room.Index, Count), Lifted = room.Lifted is null ? null : lifted };
        }

        OnRowsChanged();
    }

    /// <summary>Marks rows that somebody has dropped or pasted, for a moment.</summary>
    /// <param name="first">The first one.</param>
    /// <param name="count">How many. Of tiles only the first one is marked.</param>
    public void MarkLanded(int first, int count)
    {
        if (_room is not null || SystemWindow is null)
        {
            return;
        }

        Landed = (first, count);
        _marking ??= new UITimer(s_markTime, EndMark);
        _marking.Start();
        OpenSlot();
    }

    private void EndMark()
    {
        Landed = null;
        if (_room is null && _slot is not null)
        {
            _slot.IsOpen = false;
        }
    }

    private void OpenSlot()
    {
        if (_slot is null)
        {
            AddChild(_slot = new RowSlot());
            _isOrderOld = true;
        }

        _slot.IsOpen = true;
        OnRowsChanged();
    }

    /// <summary>The rows go to where they are without the room.</summary>
    public void CloseRoom()
    {
        if (_room is null)
        {
            return;
        }

        KeepPlacesForDrop();
        FieldHelper.Clear(ref _room);
        _slot!.IsOpen = false;
        OnRowsChanged();
    }

    /// <summary>Remembers where somebody sees the rows, so that they go from there to where the drag, or what the app does after it, brings them.</summary>
    public void KeepPlacesForDrop()
    {
        if (_run is null || Viewer.Scroller is not { } scroller || _owner.ControlMotions.Room is var motion && motion == Motion.None)
        {
            return;
        }

        _wayOfDrop = motion with { HasFirstStep = true };
        Invalidate();
        if (_changes >= 0)
        {
            return;
        }

        _changes = 0;
        var seen = scroller.GetOffsetOnWay().Y;
        foreach (var row in _rows)
        {
            var (top, left) = GetSeenPlace(row.Bind.Index.Peek());
            (row.GlidesFrom, row.GlidesFromLeft) = (row.IsLifted ? double.NaN : top - seen, left);
        }
    }

    /// <summary>Other rows are lifted now, or none.</summary>
    public void UpdateLifted()
    {
        foreach (var row in _rows)
        {
            row.IsLifted = _owner.IsLifted(row.Bind.Index.Peek());
        }
    }

    /// <summary>Gets whether the items can go aside for something that comes between them. Tiles do when all of them have one size: in a wall, one that comes changes the lines.</summary>
    public bool CanMakeRoom => !HasSides || _heights.Items.GetCell(0) is not null;

    /// <summary>Gets where an item is seen: at its place, or in another one because of the room. The left is the distance from the start of the line, in each language.</summary>
    private (double Top, double Left) GetSeenPlace(int index)
    {
        if (!HasSides)
        {
            return (GetPlace(index).Top + (_room is { } open ? GetShift(open, index) : 0), 0);
        }

        return _room is { } room && _heights.Items.GetCell(room.GetPlace(index)) is var (top, left) ? (Top + (top / _scale), left / _scale) : (GetPlace(index).Top, _heights.Items.GetSide(index).Left / _scale);
    }

    /// <summary>Gets the place of the slot in the room, with its left as the distance from the start of the line.</summary>
    private RectF64 GetSlot(RowRoom room, double width)
    {
        if (!HasSides || _heights.Items.GetCell(room.FirstPlace) is not var (top, left))
        {
            return RectF64.FromSize(0, GetRoomTop(room), width, room.Height);
        }

        // What lands in the next lines too is marked in the first one.
        var last = room.FirstPlace + room.Places - 1;
        while (_heights.Items.GetCell(last) is var (other, _) && other > top)
        {
            last--;
        }

        return new RectF64(left / _scale, Top + (top / _scale), ((_heights.Items.GetCell(last)?.Left ?? left) + _heights.Items.GetSide(0).Width) / _scale, Top + (top / _scale) + room.Height);
    }

    /// <summary>Gets how much higher the list is because of the room.</summary>
    private double GetGrowth(RowRoom room)
        => room.Lifted is not null ? 0 : !HasSides ? room.Height : _heights.Items.GetCell(Count) is var (top, _) ? Math.Max(0, ((top - _heights.Items.Total) / _scale) + room.Height) : 0;

    /// <summary>Gets how far below its place a row is because of the room.</summary>
    private double GetShift(RowRoom room, int index)
    {
        if (room.Lifted is not { } lifted)
        {
            return index >= room.Index ? room.Height : 0;
        }

        var (before, inRoom) = (0d, 0d);
        foreach (var row in lifted)
        {
            if (row == index)
            {
                // It is in the room, below those that come first. What is too much lies behind the last one.
                var top = GetRoomTop(room);
                return Math.Min(top + inRoom, top + room.Height - GetPlace(index).Height) - GetPlace(index).Top;
            }

            inRoom += GetPlace(row).Height;
            before += row < index ? GetPlace(row).Height : 0;
        }

        return (index >= room.Index ? room.Height : 0) - before;
    }

    private double GetRoomTop(RowRoom room)
    {
        var top = room.Index < Count ? GetPlace(room.Index).Top : Count > 0 && GetPlace(Count - 1) is var (last, height) ? last + height : Top;
        for (var i = 0; i < room.Lifted?.Count; i++)
        {
            top -= room.Lifted[i] is var row && row < room.Index ? GetPlace(row).Height : 0;
        }

        return top;
    }

    /// <summary>Gets the space around all rows.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial InsetsF64 Padding { get; set; }

    /// <summary>Gets a number that changes when other rows are there, or the same ones for other items.</summary>
    [Bindable(Kind = PropertyKind.Content, IsCorrected = true)]
    private partial int Version { get; set; }

    /// <summary>Gets a number that changes when a header begins to stay at the top, or no longer does.</summary>
    [Bindable]
    private partial int StuckVersion { get; set; }

    /// <inheritdoc/>
    internal override bool StartsPictures => true;

    private ScrollViewer Viewer => _owner.ScrollPart;

    /// <summary>Gets or sets whether the user sees the last item, also when others come behind it. It goes there at once.</summary>
    /// <remarks>
    /// While the list is at its end, only the origin of the offsets moves. So a wheel that turns at the same time is not lost, also when items come with each frame. Only
    /// <see cref="ItemsView.UpdateItems"/> sets it, before the rows are found.
    /// </remarks>
    public bool StaysAtEnd { get; set; }

    /// <summary>Gets the offset that the list has written itself the last time. Another one comes from the user or from the app.</summary>
    public double OwnOffset { get; private set; } = double.NaN;

    /// <summary>Finds the row of an item, or <see langword="null"/> when it has none.</summary>
    public ItemRow? Find(int index)
    {
        var place = FindPlace(index);
        return place < _rows.Count && _rows[place].Index == index ? _rows[place] : null;
    }

    /// <summary>Finds the row of the current item, and makes it when the item is the current one only since the last frame, such as one that the app has just added.</summary>
    /// <returns>The row, or <see langword="null"/> without a window.</returns>
    public ItemRow? FindCurrent(int index)
    {
        if (Find(index) is { } known || _run is null || (uint)index >= (uint)Count)
        {
            return Find(index);
        }

        using var untracked = Run.Untracked();
        var row = Make(index);
        _rows.Insert(FindPlace(index), row);

        // The next update puts the children in their order, and keeps the row of the current item wherever it is.
        _isOrderOld = true;
        OnRowsChanged();
        Invalidate();
        return row;
    }

    /// <summary>Gets how far an item is from the top of the content, and how high it is.</summary>
    public (double Top, double Height) GetPlace(int index)
        => (Top + (_heights.Items.GetTop(index) / _scale), index < Count ? _heights.Items.GetHeight(index) / _scale : 0);

    /// <summary>Gets where an item is, also in a line with several ones. This is the place of its row, from left to right in each language.</summary>
    public RectF64 GetBounds(int index)
    {
        var ((top, height), padding, width) = (GetPlace(index), Visual.Round(Padding, _scale), Bind.Size.Peek().Width);
        var (left, wide) = GetSide(index, Math.Max(0, width - padding.Size.Width));
        left += padding.Left;
        return RectF64.FromSize(IsRightToLeft ? width - left - wide : left, top, wide, height);
    }

    /// <summary>Gets what a row covers: the whole width of the list, or its part of a line. In a tree it begins at the depth of the item.</summary>
    public RectF64 GetSeenBounds(int index)
    {
        if (HasSides)
        {
            return GetBounds(index);
        }

        var ((top, height), (left, right)) = (GetPlace(index), (double.NegativeInfinity, double.PositiveInfinity));
        if (Find(index) is { Indent: > 0 and var indent } row)
        {
            var (start, width) = (row.Bind.Position.Peek().X, row.Bind.Size.Peek().Width);
            (left, right) = IsRightToLeft ? (left, start + width - indent) : (start + indent, right);
        }

        return new RectF64(left, top, right, top + height);
    }

    /// <summary>Gets whether a line has several items.</summary>
    public bool HasSides => _heights.Items.HasSides;

    /// <summary>Gets the room between two items of a line.</summary>
    public double Spacing => _tiles.Spacing;

    /// <summary>Gets the first and the last item of the line of an item.</summary>
    public (int First, int Last) GetLine(int index) => _heights.Items.GetLine(index);

    /// <summary>Gets what is not the same any more when a line can have other items or sides, although the items are the same.</summary>
    public (ItemLayout Layout, int Version) Shape => (_heights.Items, _heights.Items.Version);

    /// <summary>Finds what a rectangle touches.</summary>
    /// <param name="area">The rectangle, from left to right in each language. What is only between two lines touches none.</param>
    public TouchedLines FindTouched(RectF64 area)
    {
        var items = _heights.Items;
        var (top, bottom) = ((long)Math.Floor((area.Top - Top) * _scale), (long)Math.Floor((area.Bottom - Top) * _scale));
        if (Count == 0 || bottom < 0 || top >= items.Total)
        {
            return TouchedLines.None;
        }

        var (first, last) = (items.Find(top), items.GetLine(items.Find(bottom)).Last);
        if (items.GetTop(first) + items.GetHeight(first) <= top)
        {
            first = items.GetLine(first).Last + 1;
        }

        if (!HasSides)
        {
            return new TouchedLines(first, last, 0, 0);
        }

        var (width, left) = (Bind.Size.Peek().Width, Visual.Round(Padding, _scale).Left);
        var (start, end) = IsRightToLeft ? (width - area.Right, width - area.Left) : (area.Left, area.Right);
        return new TouchedLines(first, last, (int)Math.Floor((start - left) * _scale), (int)Math.Floor((end - left) * _scale));
    }

    /// <summary>Gets which items of a line are touched. Without one the last is before the first.</summary>
    /// <param name="line">The first item of the line.</param>
    /// <param name="touched">What is touched.</param>
    public (int First, int Last) GetTouched(int line, in TouchedLines touched)
        => touched.HasLineOf(line) ? _heights.Items.GetTouched(line, touched.Left, touched.Right) : (line, line - 1);

    /// <summary>Finds the item of a line that is the nearest one to a place.</summary>
    /// <param name="index">An item of the line.</param>
    /// <param name="x">The place, from left to right in each language.</param>
    public int FindInLine(int index, double x)
    {
        var (first, last) = GetLine(index);
        var (nearest, distance) = (first, double.PositiveInfinity);
        for (var i = first; i <= last; i++)
        {
            var bounds = GetBounds(i);
            if (Math.Max(bounds.Left - x, x - bounds.Right) is var away && away < distance)
            {
                (nearest, distance) = (i, away);
            }
        }

        return nearest;
    }

    private (double Left, double Width) GetSide(int index, double width)
        => _heights.Items.HasSides ? _heights.Items.GetSide(index) is var (left, wide) ? (left / _scale, wide / _scale) : default : (0, width);

    /// <summary>Gets whether the height of an item is not only expected.</summary>
    public bool IsKnown(int index) => _heights.Items.IsKnown(index);

    /// <summary>Finds the item at a distance from the top of the content. Without items it is -1.</summary>
    /// <remarks>A place that was calculated can be a very small part of a pixel before the item that begins there.</remarks>
    public int FindIndex(double top) => _heights.Items.Find((long)Math.Floor(((top - Top) * _scale) + .001));

    /// <summary>Gets how far the first item is from the top, on a whole pixel as in the layout.</summary>
    private double Top => Visual.Round(Padding, _scale).Top;

    /// <summary>Scrolls as little as necessary to show an item.</summary>
    /// <param name="index">The index.</param>
    /// <param name="motion">How long it takes.</param>
    /// <param name="toTop">Whether the item gets to the top of the viewport, as far as what comes behind it is long enough.</param>
    public void GoTo(int index, Motion motion, bool toTop = false)
    {
        (_way, _goesToTop) = ((index, motion, double.NaN), toTop);
        Invalidate();
    }

    /// <summary>Forgets where the list wants to go.</summary>
    public void Stay() => FieldHelper.Clear(ref _way);

    /// <summary>Finds the rows again before the next frame.</summary>
    public void Invalidate() => _run?.Invalidate();

    /// <summary>All items can be other ones.</summary>
    /// <param name="count">The number of items.</param>
    public void Reset(int count)
    {
        _heights.Items.Reset(count, _fixedHeight);
        _others.Items.Reset(count, _fixedHeight);
        _hasNewHeaders = true;
        FieldHelper.Clear(ref _anchor);
        FieldHelper.Clear(ref _way);
        FieldHelper.Clear(ref _kept);
        (_isAnchorAtEnd, _changes) = (false, -1);
        Viewer.NeededWidth = 0;
    }

    /// <summary>All changes were told, and the rows have the indices of their items now. One without an index has lost its item.</summary>
    /// <param name="anchor">An item that keeps its place on the screen, by its index now, and where its top was in the content. Without one it is what was seen first.</param>
    public void FinishChanges((int Index, double Top)? anchor)
    {
        if (anchor is not null && _run is not null && Viewer.Scroller?.GetOffsetOnWay().Y > 0)
        {
            (_anchor, _isAnchorAtEnd) = (anchor, false);
        }

        _rows.Sort(static (a, b) => a.Bind.Index.Peek().CompareTo(b.Bind.Index.Peek()));
        for (var i = _rows.Count - 1; i >= 0; i--)
        {
            // Two items with the same key can have found the same place.
            var index = _rows[i].Bind.Index.Peek();
            if (index < 0 || (i > 0 && _rows[i - 1].Bind.Index.Peek() == index))
            {
                Release(i);
            }
        }

        _isOrderOld = true;
        OnRowsChanged();
        Invalidate();
    }

    /// <summary>Takes a change of the items.</summary>
    public void Apply(in ListChange change)
    {
        _anchor = _isAnchorAtEnd && !StaysAtEnd ? null : _anchor;
        KeepAnchor(mayBeEnd: StaysAtEnd);
        KeepPlaces();
        _changes += _changes >= 0 && change.Kind != ListChangeKind.Replace ? change.Count : 0;
        switch (change.Kind)
        {
            case ListChangeKind.Insert:
                Insert(change.Index, change.Count);
                break;
            case ListChangeKind.Remove:
                Remove(change.Index, change.Count);
                break;
            case ListChangeKind.Move:
                Move(change.OldIndex, change.Index, change.Count);
                break;
            case ListChangeKind.Replace:
                _heights.Items.Replace();
                _others.Items.Replace();
                break;
        }

        if (_way is { } way)
        {
            way.Index = MoveIndex(way.Index, change);
            _way = way.Index >= 0 ? way : null;
        }

        if (_kept is { } kept)
        {
            kept.Index = MoveIndex(kept.Index, change);
            _kept = kept.Index >= 0 ? kept : null;
        }

        Invalidate();
    }

    /// <summary>Gets where an item is after a change, or -1 when it has gone.</summary>
    public static int MoveIndex(int index, in ListChange change)
    {
        switch (change.Kind)
        {
            case ListChangeKind.Insert:
                return index >= change.Index ? index + change.Count : index;
            case ListChangeKind.Remove:
                return index < change.Index ? index : index >= change.Index + change.Count ? index - change.Count : -1;
            case ListChangeKind.Move:
                if (index >= change.OldIndex && index < change.OldIndex + change.Count)
                {
                    return index - change.OldIndex + change.Index;
                }

                index = index >= change.OldIndex + change.Count ? index - change.Count : index;
                return index >= change.Index ? index + change.Count : index;
            default:
                return index;
        }
    }

    /// <summary>
    /// Gets whether each width needs an answer of its own: tiles stand in other lines there, and rows without a fixed height have another one, which only an
    /// answer for this width finds for rows that are new. The one without a limit would fit into each width in which the widest row has room.
    /// </summary>
    internal override bool IsMeasuredForRoom => HasSides || _fixedHeight == 0;

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        _ = Version;
        var padding = context.Round(Padding);
        var width = Math.Max(0, context.Constraints.MaxWidth - padding.Size.Width);
        var heights = GetHeights(width);
        foreach (var row in _rows)
        {
            SetHeight(heights, row, context.Measure(row, GetConstraints(heights, row, width)));
        }

        if (_fixedHeight == 0)
        {
            KeepAnchor(mayBeEnd: true);
            heights.Items.Improve();
        }

        // The answer is right for this width only, because the rows that nobody has measured are as high as those of this width in the middle. So it says that it needs all of it.
        Viewer.NeededWidth = Math.Max(Viewer.Bind.NeededWidth.Peek(), heights.Widest + padding.Size.Width);
        var natural = new SizeF64(double.IsPositiveInfinity(width) ? heights.Widest : width, heights.Items.Total / _scale);
        var first = heights.Items.GetTop(Math.Min(Count, ItemsView.NaturalRows)) / _scale;
        natural = new SizeF64(natural.Width, natural.Height + (_room is { } room ? GetGrowth(room) : 0));
        var hints = new SizeHints { Natural = natural, Min = new SizeF64(0, first), ShrinkX = 1 }.Inflate(padding);
        Viewer.KnownHeight = hints.Natural.Height;
        return hints;
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        _ = Version;
        var padding = context.Round(Padding);
        var width = Math.Max(0, context.Bounds.Width - padding.Size.Width);
        if (_heights.Width != width)
        {
            KeepAnchor(mayBeEnd: true);
            _ = GetHeights(width);
            if (_heights.Width != width)
            {
                // The rows were chosen with the heights of the other width. These can be known from before, and then none of them is new.
                (_heights, _others) = (_others, _heights);
                _hasOtherHeights = true;
            }

            foreach (var row in _rows)
            {
                SetHeight(_heights, row, context.Measure(row, GetConstraints(_heights, row, width)));
            }

            if (_fixedHeight == 0)
            {
                // The heights for a width that the list had forgotten begin with the estimate of the other one.
                _heights.Items.Improve();
            }

            // The viewer can have an answer for this width from before the heights for it were forgotten. It is not the height here, which comes from another question.
            var height = Math.Max((_heights.Items.Total / _scale) + padding.Size.Height, Viewer.Bind.Viewport.Peek().Height);
            if (Math.Abs(height - Viewer.Bind.Extent.Peek().Height) * _scale >= .5)
            {
                OnRowsChanged();
            }
        }

        foreach (var row in _rows)
        {
            // The version tells when a row has another index. With a dependency on each one, a row that comes back would need a new list of readers.
            var index = row.Bind.Index.Peek();
            var ((top, left), height, wide) = (GetSeenPlace(index), GetPlace(index).Height, GetSide(index, width).Width);
            context.Arrange(row, RectF64.FromSize(padding.Left + left, top, wide, height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        if (_slot is { } slot && _room is { } room)
        {
            // When the room closes, the slot fades where it was.
            context.Arrange(slot, GetSlot(room, width).Offset(new SizeF64(padding.Left, 0)), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        else if (_slot is not null && Landed is var (first, count) && first + count <= Count)
        {
            var (marked, last) = (GetBounds(first), GetBounds(HasSides ? first : first + count - 1));
            var place = new RectF64(marked.Left, marked.Top, marked.Right, last.Bottom);

            // The place is one from left to right, and the layout mirrors what it gets.
            context.Arrange(_slot, IsRightToLeft ? RectF64.FromSize(context.Bounds.Width - place.Right, place.Top, place.Width, place.Height) : place, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        if (_frame is { } frame)
        {
            var place = frame.Place;
            context.Arrange(frame, IsRightToLeft ? RectF64.FromSize(context.Bounds.Width - place.Right, place.Top, place.Width, place.Height) : place, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        // Only then, so that the size of a header does not depend on how far it has gone.
        PlaceHeaders();
        Settle(context.Bounds.Height);
        var (start, end) = GetMade();
        Viewer.MadeRows = start == end ? default : (start == 0 ? 0 : GetPlace(start).Top, end == Count ? double.PositiveInfinity : GetPlace(end).Top);
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        _ = Version;
        _ = StuckVersion;
        var hasHeaders = false;
        if (_slot is { } slot)
        {
            context.Draw(slot);
        }

        foreach (var child in Children)
        {
            if (ReferenceEquals(child, _slot))
            {
                continue;
            }

            if (child is ItemRow { IsHeader: true })
            {
                hasHeaders = true;
            }
            else
            {
                context.Draw(child);
            }
        }

        // Rows go on below a header.
        for (var i = 0; hasHeaders && i < _rows.Count; i++)
        {
            if (_rows[i] is { IsHeader: true } header)
            {
                var (from, length, _) = GetStuck(header);
                using (context.Sticking(header, Viewer, from, length, header.Position.Y - from))
                {
                    context.Draw(header);
                }
            }
        }
    }

    /// <summary>Gets how much a header covers while it stays at the top. It is 0 for one that scrolls with its rows, as each one does that would leave them less than half of the list.</summary>
    private double GetCover(int header)
        => _owner.HeaderLook <= ListHeaderKind.Float && GetPlace(header).Height is var height && Fits(height * 2, Viewer.Bind.Viewport.Peek().Height) ? height : 0;

    /// <summary>Gets how much of the viewport a header that stays at the top covers now.</summary>
    public double CoveredTop => Count > 0 && _owner.FindGroup(FindIndex(Viewer.Bind.Offset.Peek().Y)) is var (header, _) ? GetCover(header) : 0;

    /// <inheritdoc/>
    internal override double GetCovered(Visual child)
    {
        if (child is not ItemRow row || _owner.FindGroup(row.Bind.Index.Peek()) is not var (header, _))
        {
            return 0;
        }

        // A header covers its rows. It is at the top itself unless the next one pushes it away.
        var isAtTop = row is { IsHeader: true, StaysAtTop: true } && row.Bind.Position.Peek().Y is var y && y > GetPlace(header).Top && (y >= Viewer.Bind.Offset.Peek().Y || IsSame(y, Viewer.Bind.Offset.Peek().Y));
        return isAtTop ? double.NegativeInfinity : row.IsHeader ? 0 : GetCover(header);
    }

    /// <summary>Gets from which offset on a header stays at the top, how far it goes until the next one pushes it away, and where it is now.</summary>
    private (double From, double Length, double Shift) GetStuck(ItemRow header)
    {
        var index = header.Bind.Index.Peek();
        var (top, height) = GetPlace(index);
        if (GetCover(index) == 0 || _owner.FindGroup(index) is not var (_, end))
        {
            return (top, 0, 0);
        }

        var length = Math.Max(0, GetPlace(end).Top - top - height);
        return (top, length, Math.Clamp(Viewer.Bind.Offset.Peek().Y - top, 0, length));
    }

    /// <summary>Gets whether somebody knows how high the rows are, about.</summary>
    internal bool HasHeights => _heights.Items.HasEstimate;

    /// <summary>Gets how much further the offset goes when the rows have their places, because the items above have changed.</summary>
    internal double ComingShift => _anchor is var (index, top) ? GetPlace(Math.Min(index, Count)).Top - top : 0;

    /// <summary>The rows of one kind look different from now on. Each one is made again.</summary>
    internal void ForgetRows(RowKind kind)
    {
        ForgetSizes();
        for (var i = _rows.Count - 1; i >= 0; i--)
        {
            if (_rows[i].Kind == kind)
            {
                Release(i);
                _isOrderOld = true;
            }
        }

        while ((TakeFrom(_free, kind) ?? TakeFrom(_spare, kind)) is { } row)
        {
            RemoveChild(row);
        }
    }

    /// <summary>Brings the headers to where they stay for the new offset. The window thread does the same while the content is on its way.</summary>
    private void PlaceHeaders()
    {
        if (_header < 0)
        {
            return;
        }

        var hasChanged = false;
        foreach (var row in _rows)
        {
            if (row.IsHeader && row.Bind.Size.Peek().Height > 0)
            {
                var (from, length, shift) = GetStuck(row);
                row.Position = new PointF64(row.Bind.Position.Peek().X, from + shift);
                hasChanged |= row.StaysAtTop != length > 0;
                row.StaysAtTop = length > 0;
            }
        }

        if (hasChanged)
        {
            StuckVersion = Bind.StuckVersion.Peek() + 1;
        }
    }

    /// <inheritdoc/>
    internal override void StartBuild(Window window)
    {
        _run = new RealizeRun(this);
        window.Queue.Enqueue(_run);
        _arrival = window.Queue.Add(EndWay, Phase.Group.GetOrder(0));
    }

    /// <inheritdoc/>
    internal override void EndBuild()
    {
        _run?.Dispose();
        _run = null;
        _arrival?.Dispose();
        _arrival = null;
        _marking?.Stop();
        EndMark();
        FieldHelper.Clear(ref _anchor);
        FieldHelper.Clear(ref _way);
        _owner.TellNeed([], isShown: false);
    }

    private LayoutConstraints GetConstraints(WidthHeights heights, ItemRow row, double width)
    {
        var (items, index) = (heights.Items, row.Bind.Index.Peek());
        return items.HasSides
            ? new LayoutConstraints(items.GetSide(index).Width / _scale, items.IsFixedHeight && !row.IsHeader ? items.GetHeight(index) / _scale : double.PositiveInfinity)
            : new LayoutConstraints(width, GetFixedHeight(row) is > 0 and var height ? height / _scale : double.PositiveInfinity);
    }

    /// <summary>Gets the height that the app gives a row, in pixels, or 0 when it is as high as its content.</summary>
    private int GetFixedHeight(ItemRow row) => row.IsHeader && _headerHeight > 0 ? _headerHeight : row.IsHeader && _heights.Items.HasSides ? 0 : _fixedHeight;

    /// <summary>When the app says how high all rows and headers are, the list is as long as it says from the start. Otherwise the headers are measured like all others, when somebody sees them.</summary>
    private void TellHeaders(ItemLayout items)
    {
        if (_fixedHeight == 0 || _headerHeight == 0 || _headerHeight == _fixedHeight || items.HasSides)
        {
            return;
        }

        // With very many groups the search for each would take longer than the length is worth.
        var most = MostToldHeaders;
        for (var index = 0; index < items.Count && most > 0 && _owner.FindGroup(index) is var (first, end); index = end, most--)
        {
            if (!items.IsKnown(first))
            {
                items.SetKnown(first, _headerHeight);
            }
        }
    }

    private void SetHeight(WidthHeights heights, ItemRow row, in SizeHints hints)
    {
        if (row.Kind == RowKind.Waiting && heights.Items.HasEstimate)
        {
            // It is as high as the others are expected to be. What it says about itself is no height of an item.
            return;
        }

        heights.Widest = Math.Max(heights.Widest, heights.Items.GetWanted(hints.Natural.Width));
        var height = GetFixedHeight(row) is > 0 and var known && (row.IsHeader || !heights.Items.HasSides) ? known : (int)Math.Max(1, Math.Round(hints.Natural.Height * _scale));
        var index = row.Bind.Index.Peek();
        if (heights.Items.WouldChange(row, index, height))
        {
            KeepAnchor(mayBeEnd: !heights.Items.IsKnown(index));
            _hasOtherHeights = true;
        }

        // The first height that is known says how many rows there have to be, also when it is by chance the one from which the list began, such as that of a line without room.
        _hasOtherHeights |= !heights.Items.HasEstimate;
        heights.Items.Measured(row, index, height);
    }

    /// <summary>Gives the rows that can be seen their items.</summary>
    private void Update()
    {
        var window = SystemWindow!;
        var version = Bind.Version.Peek();
        var scale = window.Scale;
        var (fixedHeight, headerHeight) = (GetPixels(_owner.RowHeight), GetPixels(_owner.GroupHeaderHeight));
        var (sizes, tiles) = (Scope!.Sizes, _owner.TileSettings);
        var look = _owner.RowLook;
        if (scale != _scale || fixedHeight != _fixedHeight || headerHeight != _headerHeight || sizes != _sizes || tiles != _tiles || look != _look)
        {
            KeepAnchor(mayBeEnd: true);
            (_scale, _fixedHeight, _headerHeight, _sizes, _tiles, _look) = (scale, fixedHeight, headerHeight, sizes, tiles, look);
            _heights.Items.Configure(tiles, scale);
            _others.Items.Configure(tiles, scale);
            ForgetSizes();
        }

        // From here on it hears of each change of the items.
        _owner.UpdateItems();
        if (_hasNewHeaders)
        {
            _hasNewHeaders = false;
            TellHeaders(_heights.Items);
            TellHeaders(_others.Items);
        }

        var viewer = Viewer;
        var viewport = viewer.Viewport.Height;
        var movesWithEnd = StaysAtEnd && _anchor is not null && _isAnchorAtEnd;
        if (StaysAtEnd && !movesWithEnd && Count > 0)
        {
            _goesToTop &= _way is not null;
            _way ??= (Count - 1, Motion.None, double.NaN);
        }

        GoOnWay(viewport);
        var target = viewer.Offset.Y;
        var seen = viewer.Scroller?.GetOffsetOnWay().Y ?? target;
        var max = Math.Max(0, viewer.Bind.Extent.Peek().Height - viewport);
        _cutAt = target > max ? max : double.PositiveInfinity;
        target = Math.Min(target, max);
        if (movesWithEnd)
        {
            // This is where the offset goes when the rows have their places.
            seen = target = Math.Max(0, GetPlace(Count).Top + Visual.Round(Padding, _scale).Bottom - viewport);
        }

        if (Math.Abs(seen - target) * scale >= .5)
        {
            // The user sees other rows in the next frame.
            window.Application!.FrameClock.Follow();
        }

        // The keyboard, the current item and the pointer hold rows that are scrolled away.
        _owner.FollowFocus();
        _ = _owner.CurrentIndex;
        using (Run.Untracked())
        {
            _made = KeepNumber(FindRange(seen, target, viewport));

            // The user can be back at the first of the rows before the app hears of it.
            _header = Count > 0 && _owner.FindGroup(_made.First) is var (header, _) ? header : -1;
            SetRows(window, _made.First, _made.Last);
            PlaceHeaders();
        }

        if (viewport > 0 && version == Bind.Version.Peek())
        {
            // The rows there were there before, so their heights are known. Until the list has arrived, another height of it or of a header can still change where they are seen.
            _way = StaysAtEnd || _way is not { } way ? null : way with { Offset = viewer.Bind.Offset.Peek().Y };
            if (_way is not null && IsSame(seen, target))
            {
                _arrival!.Invalidate();
            }

            if (_changes >= 0)
            {
                Glide(viewport);
            }
        }

        _owner.UpdateRows(viewer.Scroller?.GetOffsetOnWay().X ?? viewer.Offset.X);
        _owner.TellNeed(CollectionsMarshal.AsSpan(_rows), isShown: viewport > 0);

        int GetPixels(double height) => height is > 0 and < 1e6 ? (int)Math.Max(1, Math.Round(height * scale)) : 0;
    }

    /// <summary>Finds the items that need a row: those in the viewport and around it, and those that come into it while the list is scrolled.</summary>
    private (int First, int Last) FindRange(double seen, double target, double viewport)
    {
        if (Count == 0)
        {
            return (0, -1);
        }

        if (viewport <= 0 || !_heights.Items.HasEstimate)
        {
            // Nobody knows the size of the list yet, or that of a row. One row tells how high the others are.
            return (0, 0);
        }

        var (from, to) = (seen - (viewport * Around), seen + (viewport * (1 + Around)));
        if (target > seen)
        {
            to = Math.Min(target + viewport, seen + viewport + (viewport * Ahead)) + (viewport * Around);
        }
        else if (target < seen)
        {
            from = Math.Max(target, seen - (viewport * Ahead)) - (viewport * Around);
        }

        // Rows that a drag has lifted leave their places to those behind or before them.
        var more = Math.Max(0, GetTaken(_room?.Lifted) - (viewport * Around));
        (from, to) = (from - more, to + more);
        return (FindIndex(from), GetLine(FindIndex(Math.Max(from, to - (1 / _scale)))).Last);
    }

    /// <summary>
    /// Keeps some rows more than necessary when there were more before. While a list scrolls, the number that it needs goes up and down in each frame, and a
    /// row that leaves and comes back costs more than one that stays.
    /// </summary>
    private (int First, int Last) KeepNumber((int First, int Last) range)
    {
        var (first, last) = range;
        var needed = last - first + 1;
        var missing = Math.Min(Math.Min(_made.Last - _made.First + 1, needed + (needed / 4)), Count) - needed;
        for (; missing > 0; missing--)
        {
            // Those that have a row already come first.
            if (last == Count - 1 || (first > 0 && first > _made.First))
            {
                first--;
            }
            else
            {
                last++;
            }
        }

        // A line is there with all of its items, or not at all.
        return last < first ? (first, last) : (GetLine(first).First, GetLine(last).Last);
    }

    /// <summary>Makes sure that these items have a row each. A row whose item is not one of them gets another one, or waits for one.</summary>
    private void SetRows(Window window, int first, int last)
    {
        var current = _owner.Bind.CurrentIndex.Peek();
        var hasChanged = _free.Count > 0 || _isOrderOld;
        _isOrderOld = false;
        for (var i = _leaving.Count - 1; i >= 0; i--)
        {
            if (!window.IsUsing(_leaving[i]))
            {
                RemoveChild(_leaving[i]);
                _leaving.RemoveAt(i);
            }
        }

        for (var i = _rows.Count - 1; i >= 0; i--)
        {
            var row = _rows[i];
            if ((row.Index < first || row.Index > last) && row.Index != current && row.Index != _header && !window.IsUsing(row))
            {
                Release(i);
                hasChanged = true;
            }
        }

        var place = 0;
        try
        {
            // The keys go on from the current one, and the header stays at the top, also when their places are far away.
            var (before, after) = (Math.Min(current, _header), Math.Max(current, _header));
            if (before >= 0 && before < first)
            {
                Take(before);
            }

            if (after >= 0 && after < first && after != before)
            {
                Take(after);
            }

            for (var index = first; index <= last; index++)
            {
                Take(index);
            }

            if (current > last && current < Count)
            {
                Take(current);
            }
        }
        finally
        {
            // Also when a row could not be made, the others are there.
            while (place < _rows.Count)
            {
                _next.Add(_rows[place++]);
            }

            _rows.Clear();
            _rows.AddRange(_next);
            _next.Clear();
            foreach (var row in _free)
            {
                row.IsVisible = false;
                _spare.Add(row);
            }

            _free.Clear();
            while (_spare.Count > MostSpare)
            {
                var row = _spare[^1];
                _spare.RemoveAt(_spare.Count - 1);
                RemoveChild(row);
            }

            if (hasChanged)
            {
                SortChildren();
                OnRowsChanged();
            }
        }

        void Take(int index)
        {
            // Those before it are held by the keyboard or the pointer.
            while (place < _rows.Count && _rows[place].Index < index)
            {
                _next.Add(_rows[place++]);
            }

            if (place < _rows.Count && _rows[place].Index == index)
            {
                _next.Add(_rows[place++]);
                return;
            }

            hasChanged = true;
            _next.Add(Make(index));
        }
    }

    /// <summary>Gives a row that is free to an item, or makes one.</summary>
    private ItemRow Make(int index)
    {
        if (TakeFree(_owner.GetKind(index)) is { } row)
        {
            try
            {
                _owner.SetItem(row, index);
            }
            catch
            {
                row.IsVisible = false;
                _spare.Add(row);
                throw;
            }

            row.Index = index;
            row.IsLifted = _owner.IsLifted(index);
            row.GlidesFrom = double.NaN;
            row.IsVisible = true;
            return row;
        }

        var made = _owner.CreateRow(index);
        (made.Index, made.IsLifted) = (index, _owner.IsLifted(index));
        try
        {
            AddChild(made);
        }
        catch
        {
            // Something in it cannot live in a window. The list does not know a half of it.
            RemoveChild(made);
            throw;
        }

        return made;
    }

    /// <summary>Gets a row without an item.</summary>
    private ItemRow? TakeFree(RowKind kind) => TakeFrom(_free, kind) ?? TakeFrom(_spare, kind);

    private static ItemRow? TakeFrom(List<ItemRow> rows, RowKind kind)
    {
        for (var i = rows.Count - 1; i >= 0; i--)
        {
            if (rows[i].Kind == kind)
            {
                var row = rows[i];
                rows.RemoveAt(i);
                return row;
            }
        }

        return null;
    }

    /// <summary>A row has no item any more. What somebody has used goes, and another item gets one that is new.</summary>
    private void Release(int place)
    {
        var row = _rows[place];
        _rows.RemoveAt(place);

        // Who still knows the row does not find another item by it.
        row.Index = -1;
        if (SystemWindow is not { } window)
        {
            RemoveChild(row);
        }
        else if (window.IsUsing(row))
        {
            row.IsVisible = false;
            _leaving.Add(row);
        }
        else if (row.HasBeenUsed)
        {
            RemoveChild(row);
        }
        else
        {
            row.EndGlide();
            row.Renew();
            _free.Add(row);
        }
    }

    private void Insert(int index, int count)
    {
        _heights.Items.Insert(index, count);
        _others.Items.Insert(index, count);
        _hasNewHeaders = true;
        MoveRows(new ListChange(ListChangeKind.Insert, index, count, index));
        if (_anchor is var (anchor, top) && index <= anchor)
        {
            _anchor = (anchor + count, top);
        }
    }

    private void Remove(int index, int count)
    {
        _heights.Items.Remove(index, count);
        _others.Items.Remove(index, count);
        MoveRows(new ListChange(ListChangeKind.Remove, index, count, index));
        if (_anchor is var (anchor, top))
        {
            // After an item that has gone comes the next one. When there is none, what comes there has nothing to do with it.
            _anchor = anchor >= index + count ? (anchor - count, top) : anchor < index ? (anchor, top) : index < Count ? (index, top) : null;
        }
    }

    private void Move(int oldIndex, int index, int count)
    {
        // The rows keep their items. Only for the anchor it is as if they had gone and others had come.
        var anchor = _anchor;
        _heights.Items.Remove(oldIndex, count);
        _others.Items.Remove(oldIndex, count);
        _heights.Items.Insert(index, count);
        _others.Items.Insert(index, count);
        _hasNewHeaders = true;
        MoveRows(new ListChange(ListChangeKind.Move, index, count, oldIndex));
        if (anchor is var (item, top))
        {
            item = item >= oldIndex + count ? item - count : Math.Min(item, oldIndex);
            _anchor = (index <= item ? item + count : item, top);
        }
    }

    private void MoveRows(in ListChange change)
    {
        foreach (var row in _rows)
        {
            row.Index = MoveIndex(row.Bind.Index.Peek(), change);
        }
    }

    /// <summary>A screen reader and the Tab key go through the rows in the order of the items.</summary>
    private void SortChildren()
    {
        var children = ArrayPool<Visual>.Shared.Rent(_rows.Count + _spare.Count + _leaving.Count + 2);
        var count = 0;
        foreach (var row in _rows)
        {
            children[count++] = row;
        }

        foreach (var row in _spare)
        {
            children[count++] = row;
        }

        foreach (var row in _leaving)
        {
            children[count++] = row;
        }

        if (_frame is not null)
        {
            children[count++] = _frame;
        }

        if (_slot is not null)
        {
            children[count++] = _slot;
        }

        ReorderChildren(children.AsSpan(0, count));
        ArrayPool<Visual>.Shared.Return(children, clearArray: true);
    }

    private void OnRowsChanged() => Version = Bind.Version.Peek() + 1;

    private int FindPlace(int index)
    {
        var (start, end) = (0, _rows.Count);
        while (start < end)
        {
            var middle = (start + end) / 2;
            (start, end) = _rows[middle].Index < index ? (middle + 1, end) : (start, middle);
        }

        return start;
    }

    /// <summary>Gets the items around the middle of the rows that all have one, without those that are held far away.</summary>
    private (int Start, int End) GetMade()
    {
        if (_rows.Count == 0)
        {
            return default;
        }

        var place = Math.Min(FindPlace(FindIndex(Viewer.Scroller?.GetOffsetOnWay().Y ?? 0)), _rows.Count - 1);
        var (start, end) = (place, place);
        while (start > 0 && _rows[start - 1].Index == _rows[start].Index - 1)
        {
            start--;
        }

        while (end + 1 < _rows.Count && _rows[end + 1].Index == _rows[end].Index + 1)
        {
            end++;
        }

        return (_rows[start].Index, _rows[end].Index + 1);
    }

    /// <summary>Remembers what the user sees, before something changes above it.</summary>
    /// <param name="mayBeEnd">Whether a list at its end stays there: only the heights that nobody has known change, and the user has gone to the end.</param>
    private void KeepAnchor(bool mayBeEnd = false)
    {
        if (_anchor is not null || Count == 0 || Viewer.Scroller is not { } scroller || Viewer.Bind.Viewport.Peek().Height <= 0)
        {
            return;
        }

        var (offset, target, max) = (scroller.GetOffsetOnWay().Y, Viewer.Bind.Offset.Peek().Y, Viewer.PeekMaxOffset().Y);
        if (Fits(offset, 0) && Fits(target, 0))
        {
            return;
        }

        // A list that is there is not on its way, also when its place differs from the end by a very small part of a pixel.
        var (isAtEnd, goesToEnd) = (Fits(max, offset), Fits(max, target));
        _isAnchorAtEnd = mayBeEnd && isAtEnd && goesToEnd;
        _endTarget = goesToEnd && !isAtEnd ? target : double.NaN;
        var index = _isAnchorAtEnd ? Count : FindIndex(offset);
        if (!_isAnchorAtEnd && _kept is var (kept, at) && IsSame(at, offset) && kept < Count && GetLine(index) is var (first, last) && kept >= first && kept <= last)
        {
            index = kept;
        }

        _anchor = (index, GetPlace(index).Top);
    }

    /// <summary>Remembers where the user sees each row, before some items change.</summary>
    private void KeepPlaces()
    {
        if (_changes >= 0 || _heights.Items.HasSides || _owner.Bind.RowMotion.Peek() == Motion.None || Viewer.Scroller is not { } scroller || Viewer.Bind.Viewport.Peek().Height <= 0)
        {
            return;
        }

        var seen = scroller.GetOffsetOnWay().Y;
        if (Math.Abs(seen - Viewer.Bind.Offset.Peek().Y) * _scale >= .5)
        {
            // All of them are on their way already.
            return;
        }

        _changes = 0;
        foreach (var row in _rows)
        {
            row.GlidesFrom = GetPlace(row.Bind.Index.Peek()).Top - seen;
        }
    }

    /// <summary>Lets the rows go from where the user has seen them to their new places.</summary>
    private void Glide(double viewport)
    {
        var (seen, motion, isFew) = (Viewer.Scroller!.GetOffsetOnWay().Y, _wayOfDrop ?? _owner.Bind.RowMotion.Peek(), _wayOfDrop is not null || _changes is > 0 and <= MostGlides);
        _changes = -1;
        FieldHelper.Clear(ref _wayOfDrop);
        foreach (var row in _rows)
        {
            var (from, (top, left), height) = (row.GlidesFrom, GetSeenPlace(row.Bind.Index.Peek()), GetPlace(row.Bind.Index.Peek()).Height);
            var across = HasSides ? (row.GlidesFromLeft - left) * (IsRightToLeft ? -1 : 1) : 0;
            row.GlidesFrom = double.NaN;
            top -= seen;
            if (!isFew || row.IsLifted)
            {
                continue;
            }

            if (double.IsNaN(from))
            {
                if (top < viewport && top + height > 0)
                {
                    row.StartGlide().Come(motion);
                }
            }
            else if ((Math.Abs(from - top) * _scale >= .5 || Math.Abs(across) * _scale >= .5) && Math.Abs(from - top) <= viewport && Math.Min(from, top) < viewport && Math.Max(from, top) + height > 0)
            {
                row.StartGlide().GlideFrom(new SizeF64(across, from - top), motion);
            }
        }
    }

    /// <summary>Called when all rows have their places. Scrolls so that the user sees at the same place what was there before.</summary>
    /// <param name="height">The height of the content now.</param>
    private void Settle(double height)
    {
        if (_way is { Offset: double.NaN } || _hasOtherHeights || _changes >= 0 || height - Viewer.Bind.Viewport.Peek().Height > _cutAt)
        {
            // The items can be somewhere else than it was expected, and there can be room for more rows, or for the offset of the app.
            _hasOtherHeights = false;
            Invalidate();
        }

        if (_anchor is not var (index, top) || Viewer.Scroller is not { } scroller)
        {
            return;
        }

        FieldHelper.Clear(ref _anchor);
        _kept = HasSides && index < Count ? (index, Viewer.Bind.Offset.Peek().Y) : null;
        if (!Viewer.CanWriteOffset)
        {
            // The app calculates it, and hears of the change by itself.
            return;
        }

        var by = GetPlace(Math.Min(index, Count)).Top - top;
        if (Math.Abs(by) * _scale < .5)
        {
            return;
        }

        // What goes to the start or to the end still does so.
        var (seen, target) = (scroller.GetOffsetOnWay().Y, Viewer.Bind.Offset.Peek().Y);
        var next = target <= 0 && seen > 0 ? 0 : target == _endTarget ? Math.Max(0, height - Viewer.Bind.Viewport.Peek().Height) : target + by;
        Viewer.MoveOrigin(new SizeF64(0, by), new PointF64(Viewer.Bind.Offset.Peek().X, Math.Clamp(next, 0, Math.Max(0, height - Viewer.Bind.Viewport.Peek().Height))));
        OwnOffset = Viewer.Bind.Offset.Peek().Y;
        _kept = _kept is { } last ? last with { Offset = OwnOffset } : null;
        if (_way is { Offset: not double.NaN } way)
        {
            _way = way with { Offset = OwnOffset };
        }

        // The user sees other items than expected while the list is on its way, also when it goes to the same offset as before.
        Invalidate();
    }

    /// <summary>Gets whether the list still goes to an item.</summary>
    public bool IsOnWay => _way is not null;

    /// <summary>The list is where it wanted to go. What has changed in the same turn has its place now, and has asked for the rows again if it was necessary.</summary>
    private void EndWay()
    {
        using var untracked = Run.Untracked();
        if (_way is { Offset: not double.NaN } && Viewer.Scroller is { } scroller && IsSame(scroller.GetOffsetOnWay().Y, Viewer.Bind.Offset.Peek().Y))
        {
            FieldHelper.Clear(ref _way);
        }
    }

    /// <summary>Gets whether two places are on the same pixel. What was calculated in two ways differs by a very small part of one.</summary>
    private bool IsSame(double a, double b) => Math.Abs(a - b) * _scale < .5;

    /// <summary>Gets whether there is room for a height.</summary>
    private bool Fits(double height, double room) => (height - room) * _scale < .5;

    /// <summary>Goes on to the item that somebody wants to see. When the rows there have other heights than expected, this takes more than one step.</summary>
    private void GoOnWay(double viewport)
    {
        if (_way is not var (index, motion, goal) || viewport <= 0)
        {
            return;
        }

        if (index >= Count || !Viewer.CanWriteOffset)
        {
            FieldHelper.Clear(ref _way);
            return;
        }

        var viewer = Viewer;
        var ((top, height), offset) = (GetPlace(index), viewer.Bind.Offset.Peek());
        if (!double.IsNaN(goal) && !IsSame(offset.Y, goal) && !IsSame(offset.Y, Math.Min(goal, viewer.PeekMaxOffset().Y)))
        {
            // Somebody has scrolled meanwhile.
            FieldHelper.Clear(ref _way);
            return;
        }

        // Before the first item and after the last one is the space around all, when there is room for it.
        var (start, end) = (index == 0 ? 0 : top, index == Count - 1 ? top + height + Padding.Bottom : top + height);
        var last = StaysAtEnd && index == Count - 1 ? end - viewport : double.NaN;
        (start, end) = Fits(end - start, viewport) ? (start, end) : (top, top + height);
        if (_owner.FindGroup(index) is var (header, _) && header != index)
        {
            // With the first item the header comes into view when there is room for both, and nothing is seen below a header that stays at the top.
            var cover = GetCover(header);
            var above = index == header + 1 ? GetPlace(header).Height : cover;
            start -= cover > 0 || Fits(top + height - start + above, viewport) ? above : 0;
            start = index == 1 && Fits(end, viewport) ? 0 : start;
        }

        var wanted = Math.Max(0, !double.IsNaN(last) ? last
            : _goesToTop ? Math.Min(start, GetPlace(Count).Top + Padding.Bottom - viewport)
            : Math.Min(start, Math.Max(offset.Y, end - viewport)));
        if (IsSame(wanted, offset.Y))
        {
            return;
        }

        // Nobody can follow a long way with the eye, and all of its rows would have to be made. What is corrected after it is no way to follow either.
        motion = Math.Abs(wanted - offset.Y) > viewport * Ahead ? Motion.None : motion;
        viewer.ScrollTo(new PointF64(offset.X, wanted), motion);
        OwnOffset = wanted;
        _way = (index, motion, double.NaN);
    }

    /// <summary>Forgets how wide and how high the rows were, because all of them show something else, or in another size. This is so for those out of view too, which nobody measures now.</summary>
    private void ForgetSizes()
    {
        KeepAnchor(mayBeEnd: true);
        _heights.Items.Reset(Count, _fixedHeight);
        _others.Items.Reset(Count, _fixedHeight);
        _hasNewHeaders = true;
        (_heights.Widest, _others.Widest, Viewer.NeededWidth) = (0, 0, 0);
        OnRowsChanged();
    }

    /// <summary>Gets the heights for a width. Those for the width that nobody wants any more are forgotten.</summary>
    private WidthHeights GetHeights(double width)
    {
        if (_heights.Width == width)
        {
            return _heights;
        }

        if (_others.Width != width)
        {
            _others.Items.Reset(Count, _fixedHeight > 0 ? _fixedHeight : _heights.Items.HasEstimate ? _heights.Items.Estimate : 0);
            (_others.Width, _others.Widest) = (width, 0);
            _others.Items.SetWidth(width);
            TellHeaders(_others.Items);
            _others.Items.StartFrom(_heights.Items, CollectionsMarshal.AsSpan(_rows));
        }

        if (double.IsNaN(_heights.Width))
        {
            (_heights, _others) = (_others, _heights);
            return _heights;
        }

        return _others;
    }

    private sealed class WidthHeights(ItemLayout items)
    {
        public ItemLayout Items { get; } = items;

        /// <summary>The width of the rows.</summary>
        public double Width { get; set; } = double.NaN;

        /// <summary>The width that the widest row wants.</summary>
        public double Widest { get; set; }
    }

    private sealed class RealizeRun(ItemRows rows) : Run
    {
        public override int Order => Phase.Build.GetOrder(rows.Depth);

        public override string ToString() => $"Rows of {rows._owner}";

        protected override void Execute()
        {
            try
            {
                rows.Update();
            }
            catch (Exception exception) when (FailedParts.TryShow(rows, exception))
            {
            }
        }

        protected override void OnInvalidated(in RunInvalidation invalidation) => rows.SystemWindow?.Queue.Enqueue(this, invalidation);
    }
}
