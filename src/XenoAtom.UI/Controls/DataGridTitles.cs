// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The titles of the columns that stay, or of those that are scrolled to the side, with the fields for their filters below them.</summary>
internal sealed partial class DataGridTitles : Visual
{
    private readonly DataGridHeader _header;
    private readonly ColumnPart _part;

    // The parts of each column, in the order of the columns.
    private readonly List<Part> _parts = [];

    // The common titles of columns. Those after the first ones are hidden and wait.
    private readonly List<DataGridGroupTitle> _groups = [];

    // Hidden parts that the next columns get, so that nothing is made while somebody scrolls to the side.
    private readonly List<Part> _free = [];

    // Used again each time that the children are brought into their order.
    private readonly List<Visual> _order = [];

    // Whether something was added that does not have its place among the children yet.
    private bool _hasNewParts;

    private readonly LeavingParts _leaving;

    public DataGridTitles(DataGridHeader header, ColumnPart part)
    {
        (_header, _part, _leaving) = (header, part, new LeavingParts(this, RemoveChild));
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
    }

    /// <summary>Gets or sets where these titles are seen in the header.</summary>
    [Bindable]
    public partial RectF64 SeenPart { get; set; }

    /// <summary>Gets where a title goes that the hand holds, or <see cref="double.NaN"/>.</summary>
    [Bindable]
    private partial double Insertion { get; set; } = double.NaN;

    /// <inheritdoc/>
    internal override ScrollLink? FollowedScroll
        => _part == ColumnPart.Scrolled && _header.Grid.ScrollPart.Scroller is { } scroller ? new ScrollLink(scroller, new SizeF64(1, 0), SeenPart) : null;

    private GridColumns Columns => _header.Columns;

    /// <summary>Makes the titles that are needed now. It runs before the header is measured.</summary>
    public void Update()
    {
        var places = Columns.Places!;
        var (first, end) = _part == ColumnPart.Scrolled ? Columns.Reach : places.GetRange(_part);
        var (firstHere, endHere) = places.GetRange(_part);
        _leaving.Update();
        for (var i = _parts.Count - 1; i >= 0; i--)
        {
            // One that somebody uses stays while it is scrolled away.
            var index = places.IndexOf(_parts[i].Column);
            var isHere = index >= firstHere && index < endHere;
            if ((index < first || index >= end) && !(isHere && IsUsed(_parts[i])))
            {
                Free(_parts[i], isKept: index >= 0);
                _parts.RemoveAt(i);
            }
        }

        for (var i = first; i < end; i++)
        {
            var column = places.Items[i].Column;
            var part = Find(column);
            if (part is null)
            {
                if (_free.Count > 0)
                {
                    part = _free[^1];
                    _free.RemoveAt(_free.Count - 1);
                    part.Show(column);
                }
                else
                {
                    part = new Part(column, new DataGridTitle(_header, column));
                    _hasNewParts = true;
                    AddChild(part.Title);
                }

                _parts.Add(part);
            }

            if (column.IsResizable != part.Seam is not null)
            {
                part.Seam = Set(part.Seam, column.IsResizable ? new DataGridSeam(_header, column) : null);
            }

            var hasFilter = Columns.ShowsFilters && column.IsFilterable;
            if (hasFilter != part.Filter is not null)
            {
                part.Filter = Set(part.Filter, hasFilter ? CreateFilter(column) : null);
            }
        }

        // As many as there are can wait: at the first and the last columns fewer are near the viewport than between them. The others go.
        for (var i = _free.Count - 1; i >= Math.Max(LeastFree, _parts.Count); i--)
        {
            Remove(_free[i]);
            _free.RemoveAt(i);
        }

        UpdateGroups(places, first, end, firstHere, endHere);
        SortParts(places);
    }

    /// <summary>Makes the common titles of columns near the viewport. Each one has the room of all its columns, also of those further away, so its text does not move.</summary>
    private void UpdateGroups(ColumnPlaces places, int first, int end, int firstHere, int endHere)
    {
        var items = places.Items;
        var count = 0;
        for (var i = first; i < end && places.HasGroups; i++)
        {
            if (items[i].Group is not { } text)
            {
                continue;
            }

            var start = i;
            while (start > firstHere && items[start - 1].Group == text)
            {
                start--;
            }

            while (i + 1 < endHere && items[i + 1].Group == text)
            {
                i++;
            }

            if (count == _groups.Count)
            {
                _groups.Add(new DataGridGroupTitle());
                _hasNewParts = true;
                AddChild(_groups[count]);
            }

            var title = _groups[count++];
            (title.Text, title.Place, title.IsVisible) = (text, (items[start].Left, items[i].Right), true);
        }

        for (; count < _groups.Count; count++)
        {
            _groups[count].IsVisible = false;
        }
    }

    /// <summary>Shows where a title goes when the hand lets it go.</summary>
    public void ShowInsertion(DataGridColumn column, double x) => Insertion = FindInsertion(column, x)?.X ?? double.NaN;

    public void HideInsertion() => Insertion = double.NaN;

    /// <summary>Finds the place for a title.</summary>
    /// <param name="column">Its column.</param>
    /// <param name="x">Where the hand is, in this visual.</param>
    /// <returns>The column after it, or <see langword="null"/> at the end, and the place in this visual from the start. There is none when the title would stay where it is.</returns>
    public (DataGridColumn? Before, double X)? FindInsertion(DataGridColumn column, double x)
    {
        if (Columns.Bind.Places.Peek() is not { } places)
        {
            return null;
        }

        // A title stays among those that are scrolled with it.
        var ((first, end), start) = (places.GetRange(_part), places.GetLeft(_part));
        x = start + (IsRightToLeft ? Size.Width - x : x);
        var next = first;
        while (next < end && x >= (places.Items[next].Left + places.Items[next].Right) / 2)
        {
            next++;
        }

        var index = places.IndexOf(column);
        if (index < 0 || next == index || next == index + 1)
        {
            return null;
        }

        var edge = next < places.Items.Length ? places.Items[next].Left : places.Total;
        return (Columns.FindBefore(places, next, _part), edge - start);
    }

    /// <summary>Gets the title of a column.</summary>
    public DataGridTitle? FindTitle(DataGridColumn column) => Find(column)?.Title;

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        _ = Children.Length;
        var places = Columns.Places;

        // Fields far to the side are not made, and the header has the same height without them.
        var group = places is { HasGroups: true } ? context.Sizes.Row : 0;
        foreach (var common in _groups)
        {
            group = Math.Max(group, context.Measure(common, LayoutConstraints.Unbounded).Natural.Height);
        }

        var (title, filter) = (0d, HasFilters() ? context.Sizes.Control + FilterGap : 0);
        foreach (var part in _parts)
        {
            // It says how wide it wants to be, whatever room it has.
            title = Math.Max(title, context.Measure(part.Title, LayoutConstraints.Unbounded).Natural.Height);
            if (part.Filter is { } field)
            {
                var width = places?.IndexOf(part.Column) is >= 0 and var index ? places.Items[index].Width : 0;
                filter = Math.Max(filter, context.Measure(field, new LayoutConstraints(Math.Max(0, width - (2 * FilterSide)), double.PositiveInfinity)).Natural.Height + FilterGap);
            }
        }

        return new SizeHints(context.RoundUp(new SizeF64(places?.GetWidth(_part) ?? 0, group + title + filter)));
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        _ = Children.Length;
        if (Columns.Places is not { } places)
        {
            return;
        }

        var (start, height, group, title) = (places.GetLeft(_part), context.Bounds.Height, places.HasGroups ? Scope!.Sizes.Row : 0, 0d);
        foreach (var common in _groups)
        {
            group = Math.Max(group, context.Measure(common, LayoutConstraints.Unbounded).Natural.Height);
        }

        foreach (var common in _groups)
        {
            var (left, right) = common.Place;
            context.Arrange(common, RectF64.FromSize(left - start, 0, right - left, group), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        foreach (var part in _parts)
        {
            title = Math.Max(title, context.Measure(part.Title, LayoutConstraints.Unbounded).Natural.Height);
        }

        foreach (var part in _parts)
        {
            if (places.IndexOf(part.Column) is not (>= 0 and var index))
            {
                part.Arrange(context, default, default, default);
                continue;
            }

            var (_, left, width) = places.Items[index];
            left -= start;
            part.Arrange(
                context,
                RectF64.FromSize(left, group, width, title),
                RectF64.FromSize(left + width - Math.Min(width, DataGridSeam.Thickness), group, Math.Min(width, DataGridSeam.Thickness), title),
                RectF64.FromSize(left + FilterSide, group + title, Math.Max(0, width - (2 * FilterSide)), Math.Max(0, height - group - title - FilterGap)));
        }
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        foreach (var child in Children)
        {
            context.Draw(child);
        }

        if (Insertion is var place && !double.IsNaN(place))
        {
            var width = context.Bounds.Width;
            var x = Math.Clamp((IsRightToLeft ? width - place : place) - 1, 0, Math.Max(0, width - 2));
            context.Fill(RectF64.FromSize(x, 0, 2, context.Bounds.Height), ThemeColor.Accent);
        }
    }

    private const double FilterSide = 2;
    private const double FilterGap = 4;
    private const int LeastFree = 4;

    private bool HasFilters()
    {
        if (Columns.ShowsFilters)
        {
            foreach (var column in Columns.Set.Columns)
            {
                if (column.IsFilterable)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static TextBox CreateFilter(DataGridColumn column)
    {
        var field = new TextBox { IsClearable = true }.Text(column.Bind.Filter);
        return field.Name(() => UIStrings.Of(field).GetFilterName(column.ShownTitle));
    }

    /// <summary>Tab and a screen reader go through the titles in the order of the columns, and then through the filters.</summary>
    private void SortParts(ColumnPlaces places)
    {
        // It runs in each frame in which the grid scrolls. Nearly always all are sorted already, except a few at one end.
        var isSorted = true;
        for (var i = 1; i < _parts.Count; i++)
        {
            var (part, index, to) = (_parts[i], places.IndexOf(_parts[i].Column), i);
            while (to > 0 && places.IndexOf(_parts[to - 1].Column) > index)
            {
                _parts[to] = _parts[to - 1];
                to--;
            }

            _parts[to] = part;
            isSorted &= to == i;
        }

        if (isSorted && !_hasNewParts)
        {
            return;
        }

        _hasNewParts = false;
        _order.AddRange(_groups);
        foreach (var part in _parts)
        {
            _order.Add(part.Title);
            if (part.Seam is { } seam)
            {
                _order.Add(seam);
            }
        }

        foreach (var part in _parts)
        {
            if (part.Filter is { } filter)
            {
                _order.Add(filter);
            }
        }

        foreach (var part in _free)
        {
            _order.Add(part.Title);
            if (part.Seam is { } seam)
            {
                _order.Add(seam);
            }
        }

        _order.AddRange(_leaving.Parts);
        ReorderChildren(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_order));
        _order.Clear();
    }

    private Part? Find(DataGridColumn column)
    {
        foreach (var part in _parts)
        {
            if (ReferenceEquals(part.Column, column))
            {
                return part;
            }
        }

        return null;
    }

    private T? Set<T>(T? old, T? visual)
        where T : Visual
    {
        if (old is not null)
        {
            _leaving.Add(old);
        }

        if (visual is not null)
        {
            _hasNewParts = true;
            AddChild(visual);
        }

        return visual;
    }

    private bool IsUsed(Part part) => SystemWindow!.IsUsing(part.Title) || (part.Seam is { } seam && SystemWindow.IsUsing(seam)) || (part.Filter is { } filter && SystemWindow.IsUsing(filter));

    /// <summary>Takes a part from its column. The next column gets it, unless the column has gone for another reason than scrolling.</summary>
    private void Free(Part part, bool isKept)
    {
        if (!isKept)
        {
            Remove(part);
            return;
        }

        // What somebody has written and undone belongs to one column.
        part.Filter = Set(part.Filter, null);
        part.Hide();
        _free.Add(part);
    }

    private void Remove(Part part)
    {
        _leaving.Add(part.Title);
        _ = Set(part.Seam, null);
        _ = Set(part.Filter, null);
    }

    private sealed class Part(DataGridColumn column, DataGridTitle title)
    {
        public DataGridColumn Column { get; private set; } = column;

        public DataGridTitle Title => title;

        public DataGridSeam? Seam { get; set; }

        public TextBox? Filter { get; set; }

        public void Show(DataGridColumn column)
        {
            (Column, title.Column, title.IsVisible) = (column, column, true);
            if (Seam is { } seam)
            {
                (seam.Column, seam.IsVisible) = (column, true);
            }
        }

        public void Hide()
        {
            title.IsVisible = false;
            if (Seam is { } seam)
            {
                seam.IsVisible = false;
            }
        }

        public void Arrange(ArrangeContext context, RectF64 ofTitle, RectF64 ofSeam, RectF64 ofFilter)
        {
            context.Arrange(title, ofTitle, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            if (Seam is { } seam)
            {
                context.Arrange(seam, ofSeam, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            }

            if (Filter is { } filter)
            {
                context.Arrange(filter, ofFilter, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            }
        }
    }
}
