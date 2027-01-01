// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI.Controls;

/// <summary>What a grid knows of its columns: their places, the order of the items, the column to which the keys have gone. The items have no part in it.</summary>
/// <param name="grid">The grid.</param>
internal abstract partial class GridColumns(ItemsView grid)
{
    // How many viewports of columns are made before only those near the viewport are.
    private const double AllWithin = 3;

    /// <summary>How far a key moves the end of a column.</summary>
    public const double Step = 16;

    private Computed<ColumnSet>? _set;

    // How often the user had scrolled when items have come, gone or moved.
    private int _userScrolls;

    /// <summary>Gets the grid.</summary>
    public ItemsView Grid => grid;

    /// <summary>Gets the columns by which the items are sorted.</summary>
    public BindableList<DataGridSort> Sorts { get; } = [];

    /// <summary>Gets whether there are fields for the filters.</summary>
    public bool ShowsFilters => Owner.ShowsFilters;

    /// <summary>Gets or sets the column to which the keys have gone.</summary>
    public DataGridColumn? Current
    {
        get => Owner.CurrentColumn;
        set => Owner.CurrentColumn = value;
    }

    /// <summary>Gets the column with the arrows of a tree: the one that the app wants, or the first one when this one has no place.</summary>
    public DataGridColumn? TreeColumn
        => !Owner.IsTree || Places is not { Items.Length: > 0 } places ? null : places.IndexOf(Owner.TreeColumn) is >= 0 and var index ? places.Items[index].Column : places.Items[0].Column;

    // The next frame. A layout can begin again several times before it is there.
    private long Frame => grid.SystemWindow!.SceneNumber + 1;

    private IDataGrid Owner => (IDataGrid)grid;

    /// <summary>Gets where the columns are, or <see langword="null"/> before the first frame.</summary>
    [Bindable]
    public partial ColumnPlaces? Places { get; private set; }

    /// <summary>Gets which of the columns that are scrolled are near what the user sees.</summary>
    [Bindable]
    public partial (int First, int End) Reach { get; private set; }

    /// <summary>Gets the columns that are visible.</summary>
    public ColumnSet Set => (_set ??= new Computed<ColumnSet>(CreateSet)).Value;

    /// <summary>Gets the number of columns, with those that are not visible.</summary>
    protected abstract int Count { get; }

    /// <summary>Gets a column.</summary>
    protected abstract DataGridColumn GetColumn(int index);

    /// <summary>Brings a column to another place.</summary>
    protected abstract void MoveColumn(int index, int newIndex);

    /// <summary>Gets what stands in the footer below a column, or <see langword="null"/>.</summary>
    public abstract FooterText? GetFooter(DataGridColumn column);

    /// <summary>Gets the width of all columns together in a room.</summary>
    public double GetTotal(double width) => Set.GetPlaces(width, grid.SystemWindow?.Scale ?? 1).Total;

    /// <summary>Gets whether the cells of an item that is new in its row say how wide their columns are. They do not when it only came into view because the user has scrolled.</summary>
    public bool FollowsNewItems { get; private set; } = true;

    /// <summary>Finds the places again. The rows are made after this.</summary>
    /// <param name="room">The width of a row, or 0 when nobody knows it yet.</param>
    /// <param name="offset">Where the grid is scrolled to.</param>
    /// <param name="seen">Where the user sees it now.</param>
    /// <param name="isOther">Whether items have come, gone or moved since the last time.</param>
    public void Update(double room, PointF64 offset, PointF64 seen, bool isOther)
    {
        // When the app shows an item far away, its cells get the room that they need. Under the eyes of who scrolls no column moves.
        var userScrolls = grid.ScrollPart.Scroller?.UserScrolls ?? 0;
        if (isOther || userScrolls != _userScrolls)
        {
            (FollowsNewItems, _userScrolls) = (isOther, userScrolls);
        }

        using (Run.Untracked())
        {
            for (var i = 0; i < Count; i++)
            {
                // What was measured in the last layout counts from now on.
                var column = GetColumn(i);
                if (column.Widest != column.ContentWidth)
                {
                    column.ContentWidth = column.Widest;
                }
            }
        }

        var places = Set.GetPlaces(room > 0 ? room : double.PositiveInfinity, grid.SystemWindow!.Scale);
        var by = FindShift(Bind.Places.Peek(), places, seen.X);
        if (by != 0 && offset.X > 0 && grid.ScrollPart is { CanWriteOffset: true, Scroller: not null } viewer)
        {
            // What the user sees stays where it is.
            var next = new PointF64(Math.Clamp(offset.X + by, 0, Math.Max(0, places.Total - room)), offset.Y);
            viewer.MoveOrigin(new SizeF64(by, 0), next);
            (offset, seen) = (next, new PointF64(Math.Max(0, seen.X + by), seen.Y));
        }

        Places = places;
        Reach = FindReach(places, room, Math.Min(offset.X, seen.X), Math.Max(offset.X, seen.X));

        // The window thread counts from the start of what is scrolled, with the room around the rows and the columns that stay.
        var (first, end) = Reach;
        var around = grid.ScrollPart.Bind.Viewport.Peek().Width - room;
        grid.ScrollPart.MadeColumns = first >= end || room <= 0
            ? default
            : (first == places.Frozen ? 0 : places.Items[first].Left - places.FrozenWidth, end == places.ScrolledEnd ? double.PositiveInfinity : places.Items[end - 1].Right + places.EndWidth + around);
    }

    /// <summary>The user goes through the rows with the keys, so columns do not get wider because of items that come into view.</summary>
    public void OnKey() => FollowsNewItems = false;

    /// <summary>Gets how much wider the columns before the first one that the user sees have become.</summary>
    private static double FindShift(ColumnPlaces? old, ColumnPlaces places, double seen)
    {
        if (old is null || ReferenceEquals(old, places) || seen <= 0 || old.Frozen != places.Frozen || old.ScrolledEnd != places.ScrolledEnd || old.Items.Length != places.Items.Length)
        {
            return 0;
        }

        var at = seen + old.FrozenWidth;
        for (var i = old.Frozen; i < old.ScrolledEnd; i++)
        {
            if (!ReferenceEquals(old.Items[i].Column, places.Items[i].Column))
            {
                // Somebody has brought a column to another place, and wants to see it there.
                return 0;
            }

            if (old.Items[i].Right > at)
            {
                return places.Items[i].Left - places.FrozenWidth - (old.Items[i].Left - old.FrozenWidth);
            }
        }

        return 0;
    }

    /// <summary>Gets whether a column has been in a frame with its cells, so it does not get wider any more because somebody scrolls.</summary>
    public bool IsSettled(DataGridColumn column) => column.ToldIn != 0 && column.ToldIn != Frame;

    /// <summary>Tells how wide a cell wants to be.</summary>
    public void TellCell(DataGridColumn column, double width)
    {
        column.ToldIn = column.ToldIn == 0 ? Frame : column.ToldIn;
        Tell(column, width);
    }

    /// <summary>Tells how wide a cell or a title wants to be.</summary>
    public void Tell(DataGridColumn column, double width)
    {
        width = Visual.RoundUp(width, grid.SystemWindow!.Scale);
        if (width > column.Widest)
        {
            column.Widest = width;
            grid.Rows.Invalidate();
        }
    }

    /// <summary>Gets the order that a column gives the items, and which one it is of several, from 1 on.</summary>
    public (DataGridSort Sort, int Number)? FindSort(DataGridColumn column)
    {
        for (var i = 0; i < Sorts.Count; i++)
        {
            if (ReferenceEquals(Sorts[i].Column, column))
            {
                return (Sorts[i], i + 1);
            }
        }

        return null;
    }

    /// <summary>Does what a click on a title does.</summary>
    /// <param name="column">The column.</param>
    /// <param name="adds">Whether the others stay. Then the third time takes this one out.</param>
    public void Sort(DataGridColumn column, bool adds)
    {
        if (!column.IsSortable)
        {
            return;
        }

        var found = FindSort(column);
        if (!adds)
        {
            var next = new DataGridSort(column, found is { Sort.IsDescending: false });
            for (var i = Sorts.Count - 1; i > 0; i--)
            {
                Sorts.RemoveAt(i);
            }

            if (Sorts.Count > 0)
            {
                Sorts[0] = next;
            }
            else
            {
                Sorts.Add(next);
            }
        }
        else if (found is not var (sort, number))
        {
            Sorts.Add(new DataGridSort(column, IsDescending: false));
        }
        else if (sort.IsDescending)
        {
            Sorts.RemoveAt(number - 1);
        }
        else
        {
            Sorts[number - 1] = sort with { IsDescending = true };
        }
    }

    /// <summary>Gives a column a width. Those before it stay as they are, so its end is where the hand is.</summary>
    public void Resize(DataGridColumn column, double width)
    {
        if (!column.IsResizable || Places is not { } places || places.IndexOf(column) is not (>= 0 and var index))
        {
            return;
        }

        for (var i = 0; i < index; i++)
        {
            var before = places.Items[i];
            if (before.Column.Width.Kind == TrackKind.Share)
            {
                before.Column.Bind.Width.TrySetValue(With(before.Column.Width, before.Width));
            }
        }

        column.Width = With(column.Width, Visual.Round(width, places.Scale));

        static Track With(Track old, double width)
            => Track.Fixed(Math.Min(Math.Max(width, Math.Max(old.Minimum, Step * 2)), Math.Max(old.Maximum, old.Minimum))).Min(old.Minimum).Max(old.Maximum);
    }

    /// <summary>Makes a column wider or narrower.</summary>
    public void ResizeBy(DataGridColumn column, double by)
    {
        if (Places is { } places && places.IndexOf(column) is >= 0 and var index)
        {
            Resize(column, places.Items[index].Width + by);
        }
    }

    /// <summary>Makes a column as wide as its title and what can be seen of it need.</summary>
    public void Fit(DataGridColumn column)
    {
        var old = column.Width;
        (column.Widest, column.ToldIn) = (0, 0);
        column.Width = Track.Auto.Min(old.Minimum).Max(old.Maximum);

        // Also when nothing is another one, all cells are measured again.
        Fits = Bind.Fits.Peek() + 1;
        grid.Rows.Invalidate();
    }

    /// <summary>Gets a number that changes when all cells have to tell their width again.</summary>
    [Bindable]
    public partial int Fits { get; private set; }

    /// <summary>Brings a column to the place before another one, or to the end.</summary>
    public void Move(DataGridColumn column, DataGridColumn? before)
    {
        var (from, to) = (IndexOf(column), before is null ? Count : IndexOf(before));
        if (from < 0 || to < 0)
        {
            return;
        }

        to -= to > from ? 1 : 0;
        if (to != from)
        {
            MoveColumn(from, to);
        }
    }

    /// <summary>Finds before which column another one goes, so that it gets a place.</summary>
    /// <param name="places">The places of now.</param>
    /// <param name="next">The number of the place that comes after it, which can be the end.</param>
    /// <param name="part">Where the column is, and stays.</param>
    /// <returns>The column, or <see langword="null"/> at the end.</returns>
    public DataGridColumn? FindBefore(ColumnPlaces places, int next, ColumnPart part)
    {
        if (part != ColumnPart.End && next > 0 && next == places.GetRange(part).End && (part == ColumnPart.Start || next < places.Items.Length))
        {
            // Between the last one of this part and the next one with a place can be some that have no room now, and behind them it would be in the other part.
            var after = IndexOf(places.Items[next - 1].Column) + 1;
            return after < Count ? GetColumn(after) : null;
        }

        return next < places.Items.Length ? places.Items[next].Column : null;
    }

    /// <summary>Gets the current column when it has a place, and nobody hears of a change.</summary>
    public DataGridColumn? PeekCurrent()
    {
        using var untracked = Run.Untracked();
        return Places?.IndexOf(Current) >= 0 ? Current : null;
    }

    /// <summary>Goes to the next column that has a place.</summary>
    /// <returns>Whether there is one.</returns>
    public bool GoOn(int step)
    {
        if (Places is not { Items.Length: > 0 } places)
        {
            return false;
        }

        var index = places.IndexOf(Current);
        var next = index < 0 ? 0 : index + step;
        if ((uint)next >= (uint)places.Items.Length)
        {
            return false;
        }

        Current = places.Items[next].Column;
        Show(Current);
        return true;
    }

    /// <summary>Scrolls to the side until a column can be seen.</summary>
    public void Show(DataGridColumn column)
    {
        if (Places is not { } places || places.IndexOf(column) is not (>= 0 and var index) || places.GetPart(index) != ColumnPart.Scrolled)
        {
            return;
        }

        var (place, viewer) = (places.Items[index], grid.ScrollPart);
        var offset = viewer.Bind.Offset.Peek();
        var (start, end) = (place.Left - places.FrozenWidth, place.Right + places.EndWidth - places.Width);

        // At the ends the space around the rows can be seen too.
        end = index == places.ScrolledEnd - 1 ? double.PositiveInfinity : end;
        var x = Math.Clamp(Math.Min(start, Math.Max(offset.X, end)), 0, viewer.PeekMaxOffset().X);
        if (x != offset.X)
        {
            viewer.ScrollTo(new PointF64(x, offset.Y), grid.ControlMotions.Scroll);
        }
    }

    /// <summary>Gets the number of a column among all, also those without a place, or -1.</summary>
    public int IndexOf(DataGridColumn column)
    {
        for (var i = 0; i < Count; i++)
        {
            if (ReferenceEquals(GetColumn(i), column))
            {
                return i;
            }
        }

        return -1;
    }

    private ColumnSet CreateSet()
    {
        var (all, count) = (new DataGridColumn[Count], 0);
        for (var i = 0; i < all.Length; i++)
        {
            if (GetColumn(i) is { IsVisible: true } column)
            {
                // The first ones that can be seen stay, and one that is not there does not count.
                all[count++] = column;
            }
        }

        // When both are too many, those at the start stay.
        var frozen = Math.Clamp(Owner.FrozenColumns, 0, count);
        var columns = all[..count];
        return new ColumnSet(columns, Array.ConvertAll(columns, ColumnSet.Read), frozen, Math.Clamp(Owner.FrozenColumnsAtEnd, 0, count - frozen));
    }

    /// <summary>Finds the columns that need cells. A step to the side changes nothing in most cases, so that the rows are not drawn again.</summary>
    private (int First, int End) FindReach(ColumnPlaces places, double room, double from, double to)
    {
        // Before the first layout nobody knows the room, but it is not wider than the window.
        room = room > 0 ? room : grid.SystemWindow!.Size.Width;
        var (first, end) = places.GetRange(ColumnPart.Scrolled);
        if (places.Total <= room * AllWithin)
        {
            return (first, end);
        }

        // It has a viewport more at both sides, and stays until less than a half is left.
        var (start, stop) = (from + places.FrozenWidth, to + room - places.EndWidth);
        var last = Bind.Reach.Peek();
        if (last.First >= first && last.End <= end && last.First < last.End && Has(last, room / 2) && !HasTooMany(last))
        {
            return last;
        }

        while (first < end - 1 && places.Items[first].Right <= start - room)
        {
            first++;
        }

        while (end > first + 1 && places.Items[end - 1].Left >= stop + room)
        {
            end--;
        }

        return (first, end);

        bool Has((int First, int End) range, double around)
            => (range.First == places.Frozen || places.Items[range.First].Left <= start - around) && (range.End == places.ScrolledEnd || places.Items[range.End - 1].Right >= stop + around);

        bool HasTooMany((int First, int End) range) => places.Items[range.End - 1].Right - places.Items[range.First].Left > (stop - start) + (room * 4);
    }
}

/// <summary>The columns for items of a type.</summary>
internal sealed class GridColumns<T>(ItemsView grid) : GridColumns(grid)
{
    private Computed<Func<T, bool>?>? _filter;
    private Computed<Comparison<T>?>? _order;
    private Func<SortKeys<T>[]?>? _createKeys;

    /// <summary>Gets all columns, in their order.</summary>
    public BindableList<DataGridColumn<T>> Items { get; } = [];

    /// <summary>Gets or sets what counts all items for the footer.</summary>
    public ColumnTotals<T> Totals { get; set; } = null!;

    /// <summary>Gets what says whether an item matches the filters of all columns, or <see langword="null"/> without one.</summary>
    public Func<T, bool>? Filter => (_filter ??= new Computed<Func<T, bool>?>(CreateFilter)).Value;

    /// <summary>Gets the order of the items, or <see langword="null"/> when nobody has sorted them.</summary>
    public Comparison<T>? Order => (_order ??= new Computed<Comparison<T>?>(CreateOrder)).Value;

    /// <inheritdoc/>
    protected override int Count => Items.Count;

    /// <inheritdoc/>
    public override FooterText? GetFooter(DataGridColumn column)
        => column.Bind.Footer.Peek() is { } get ? new FooterText(get(), null, IsNumber: false) : ((DataGridColumn<T>)column).HasTotal ? Totals.GetText((DataGridColumn<T>)column) : null;

    /// <summary>Gets what makes the values by which <see cref="Order"/> compares. It is the same one each time.</summary>
    public Func<SortKeys<T>[]?> KeyMaker => _createKeys ??= CreateKeys;

    private CultureInfo Language => UIStrings.Of(Grid).Language;

    /// <inheritdoc/>
    protected override DataGridColumn GetColumn(int index) => Items[index];

    /// <inheritdoc/>
    protected override void MoveColumn(int index, int newIndex) => Items.Move(index, newIndex);

    private Func<T, bool>? CreateFilter()
    {
        Func<T, bool>? all = null;
        foreach (var column in Items)
        {
            if (column.IsFilterable && column.Filter is { Length: > 0 } text && !string.IsNullOrWhiteSpace(text) && column.GetFilter(text, Language) is { } filter)
            {
                all = all is { } others ? item => others(item) && filter(item) : filter;
            }
        }

        return all;
    }

    private SortKeys<T>[]? CreateKeys()
    {
        var keys = new List<SortKeys<T>>();
        foreach (var sort in Sorts)
        {
            var column = (DataGridColumn<T>)sort.Column;
            if (column.GetOrder(Language) is not null && !column.TryAddKeys(Language, sort.IsDescending, keys))
            {
                return null;
            }
        }

        return [.. keys];
    }

    private Comparison<T>? CreateOrder()
    {
        Comparison<T>? all = null;
        foreach (var sort in Sorts)
        {
            if (sort.Column is not DataGridColumn<T> column)
            {
                throw new InvalidOperationException($"{Grid} cannot be sorted by {(sort.Column is null ? "nothing" : $"{sort.Column}, whose items have another type")}.");
            }

            if (column.GetOrder(Language) is { } order)
            {
                if (sort.IsDescending)
                {
                    var up = order;
                    order = (a, b) => up(b, a);
                }

                if (column.GetMissing() is { } isMissing)
                {
                    // Nothing is neither small nor large, so it is last in both directions.
                    var present = order;
                    order = (a, b) => (isMissing(a), isMissing(b)) switch
                    {
                        (false, false) => present(a, b),
                        var (first, second) => first.CompareTo(second),
                    };
                }

                all = all is { } before ? (a, b) => before(a, b) is not 0 and var result ? result : order(a, b) : order;
            }
        }

        return all;
    }
}
