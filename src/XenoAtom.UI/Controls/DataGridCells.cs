// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>
/// The cells of one row of a grid that go together: those of the columns that stay, or those that are scrolled to the side. It draws all of them itself. Only a cell with a visual of the app and the
/// one in which somebody writes have a visual. The grid makes it.
/// </summary>
public abstract partial class DataGridCells : CellStrip
{
    /// <summary>The space at both sides of a cell.</summary>
    internal const double Side = RowShape.Side;

    private const double UnitGap = 3;

    // Above and below a visual that is higher than a row.
    private const double Above = 3;

    // The visuals of cells, with their columns. The last one can be what somebody writes with.
    private readonly List<(DataGridColumn Column, Visual Visual)> _visuals = [];

    private readonly LeavingParts _leaving;

    // What shows in the place of the arrow that something is on its way.
    private Spinner? _spinner;

    // What is kept for a cell. Columns that are scrolled away leave their place to those that come, so there are never more than near the viewport.
    private Cell[] _cells = [];
    private int _version;

    // Whether the row has got another item since the last time that the cells were measured.
    private bool _hasOtherItem = true;

    // The cell that is measured or drawn now: the index of its column, and the room in it that is left.
    private int _index;
    private bool _isDrawn;
    private bool _isCentered;
    private (double Start, double End) _room;

    // Where the content of this cell stands, and the column that says what it is.
    private TextAlign _align;
    private DataGridColumn? _source;
    private double _needed;

    private protected DataGridCells(DataGridRow? row, GridColumns columns, ColumnPart part)
    {
        (Row, Columns, Part, _leaving) = (row, columns, part, new LeavingParts(this, RemoveChild));
    }

    /// <summary>Gets the row, or <see langword="null"/> for the texts in the footer of the grid.</summary>
    public DataGridRow? Row { get; }

    /// <summary>Gets whether these are the cells that stay while the others are scrolled to the side.</summary>
    public bool IsFrozen => Part != ColumnPart.Scrolled;

    /// <summary>Gets which of the columns have their cells here.</summary>
    internal ColumnPart Part { get; }

    /// <inheritdoc/>
    public override bool IsSelected => Row is { IsSelected: true };

    /// <inheritdoc/>
    public override bool IsPointed => Row is { IsHovered: true };

    /// <inheritdoc/>
    public override bool HasKeyboard => Row is { IsListFocused: true };

    /// <inheritdoc/>
    internal override RectF64 CellPlace => GetPlace(_index);

    private RectF64 GetPlace(int index)
    {
        var places = Columns.Bind.Places.Peek()!;
        var (_, left, width) = places.Items[index];
        return Mirror(RectF64.FromSize(left - places.GetLeft(Part), 0, width, Bounds.Height));
    }

    /// <summary>Gets where the cell of a column is that has its place here.</summary>
    internal RectF64 FindPlace(DataGridColumn column) => GetPlace(Columns.Bind.Places.Peek()!.IndexOf(column));

    internal GridColumns Columns { get; }

    /// <summary>Gets the column whose cell somebody writes in, or <see langword="null"/>.</summary>
    [Bindable]
    internal partial DataGridColumn? Edited { get; private set; }

    /// <summary>Gets or sets where these cells are seen in the row.</summary>
    [Bindable]
    internal partial RectF64 SeenPart { get; set; }

    /// <summary>Gets or sets which cells of the row are selected, also those in its other parts.</summary>
    [Bindable]
    internal partial RowCells Selected { get; set; }

    /// <summary>Gets a number that changes when there are other visuals.</summary>
    [Bindable]
    private partial int VisualsVersion { get; set; }

    /// <inheritdoc/>
    internal override ScrollLink? FollowedScroll
        => !IsFrozen && Columns.Grid.ScrollPart.Scroller is { } scroller ? new ScrollLink(scroller, new SizeF64(1, 0), SeenPart) : null;

    /// <summary>Gets for which of the columns there are cells now.</summary>
    private (int First, int End) Range => Columns.Places is not { } places ? default : IsFrozen ? places.GetRange(Part) : Columns.Reach;

    /// <summary>Gets the column that says what is in a cell.</summary>
    private protected abstract DataGridColumn? Choose(DataGridColumn column);

    /// <summary>Shows a cell for its size or its picture.</summary>
    private protected abstract void ShowCell(DataGridColumn column, in CellWriter cell);

    /// <summary>Makes the visual of a cell.</summary>
    private protected abstract Visual CreateVisual(DataGridColumn column);

    /// <summary>Makes the visuals of the cells that have one, and takes those away whose columns have gone or are far away.</summary>
    internal void UpdateVisuals()
    {
        var (places, (first, end)) = (Columns.Places!, Range);
        _leaving.Update();
        for (var i = _visuals.Count - 1; i >= 0; i--)
        {
            // One that somebody uses stays while it is scrolled away. The grid ends an edit itself.
            var (column, visual) = _visuals[i];
            var index = places.IndexOf(column);
            var isHere = index >= 0 && places.GetPart(index) == Part;
            if ((index < first || index >= end) && !(isHere && SystemWindow!.IsUsing(visual)) && !ReferenceEquals(column, Bind.Edited.Peek()))
            {
                _visuals.RemoveAt(i);
                _leaving.Add(visual);
                VisualsVersion = Bind.VisualsVersion.Peek() + 1;
            }
        }

        for (var i = first; i < end; i++)
        {
            var column = places.Items[i].Column;
            if (column.HasVisuals && Find(column) is null)
            {
                var visual = CreateVisual(column);
                AddChild(visual);
                _visuals.Add((column, visual));
                VisualsVersion = Bind.VisualsVersion.Peek() + 1;
            }
        }

        var isLoading = Row?.Tree is { IsLoading: true } && Columns.TreeColumn is { } treeColumn && places.IndexOf(treeColumn) is var place && place >= first && place < end;
        if (isLoading != _spinner is not null)
        {
            if (_spinner is { } old)
            {
                _spinner = null;
                RemoveChild(old);
            }
            else
            {
                AddChild(_spinner = new Spinner());
            }

            VisualsVersion = Bind.VisualsVersion.Peek() + 1;
        }
    }

    /// <summary>Puts what somebody writes with into a cell.</summary>
    internal void StartEdit(DataGridColumn column, Visual editor)
    {
        AddChild(editor);
        _visuals.Add((column, editor));
        (Edited, VisualsVersion) = (column, Bind.VisualsVersion.Peek() + 1);
    }

    internal void EndEdit(Visual editor)
    {
        _visuals.RemoveAll(cell => ReferenceEquals(cell.Visual, editor));
        (Edited, VisualsVersion) = (null, Bind.VisualsVersion.Peek() + 1);
        RemoveChild(editor);
    }

    /// <inheritdoc/>
    internal override void OnFocusLeft(Visual? next) => Row?.Grid.OnFocusLeft(this, next);

    /// <summary>Finds the column at a place in this strip, or <see langword="null"/>.</summary>
    internal DataGridColumn? FindColumn(double x) => FindCell(x) is (>= 0 and var index, _) ? Columns.Bind.Places.Peek()!.Items[index].Column : null;

    /// <summary>Finds the cell at a place in this strip, and where the place is in it, from its start.</summary>
    /// <returns>The index of the column, or -1.</returns>
    private (int Index, double Inside) FindCell(double x)
    {
        if (Columns.Bind.Places.Peek() is { } places)
        {
            x = places.GetLeft(Part) + (IsRightToLeft ? Size.Width - x : x);
            var (first, end) = places.GetRange(Part);
            for (var i = first; i < end; i++)
            {
                if (places.Items[i] is var place && x >= place.Left && x < place.Right)
                {
                    return (i, x - place.Left);
                }
            }
        }

        return (-1, 0);
    }

    /// <summary>Gets whether a press at a place in this strip opens and closes the item.</summary>
    internal bool HitsArrow(double x)
    {
        using var untracked = Run.Untracked();
        return FindCell(x) is (>= 0 and var index, var inside) && Columns.Places!.Items[index] is var place && GetTreeStart(place) is { } start && Row!.Tree!.HasChildren
            && TreeShape.GetArrowTarget(start, 0, Sizes) is var target && inside >= target.Left && inside < Math.Min(target.Right, place.Width);
    }

    /// <summary>Gets where the arrow begins in a cell, or <see langword="null"/> when this is not the column with the arrows.</summary>
    private double? GetTreeStart(in ColumnPlace place) => Row?.Tree is { } tree && ReferenceEquals(Columns.TreeColumn, place.Column) ? tree.GetStart(place.Width, Sizes) : null;

    /// <summary>Gets the room that the arrow and the depth of the item take from a cell.</summary>
    private double GetInset(in ColumnPlace place) => GetTreeStart(place) is { } start ? TreeShape.GetIconStart(start, Sizes) - Side : 0;

    /// <summary>Gets whether a cell shows nothing at a place in this strip, such as beside a short text, or whether no column is there.</summary>
    internal bool IsFree(double x)
    {
        var (index, inside) = FindCell(x);
        if (index < 0)
        {
            return true;
        }

        var (column, _, width) = Columns.Bind.Places.Peek()!.Items[index];
        using var untracked = Run.Untracked();
        var inset = GetInset(Columns.Bind.Places.Peek()!.Items[index]);
        if (Find(column) is { } visual)
        {
            var place = visual.Bind.Position.Peek().X;
            return x < place || x >= place + visual.Bind.Size.Peek().Width;
        }

        // It is asked how wide it is, as for a column that is as wide as its content.
        Begin(index, 0, double.PositiveInfinity);
        ShowCell(column, new CellWriter(this));
        var room = Math.Max(0, width - inset - (2 * Side));
        var needed = Math.Min(_needed, room);
        var start = inset + Side + ((room - needed) * _align switch
        {
            TextAlign.End => 1,
            TextAlign.Center => .5,
            _ => 0,
        });
        return inside < start || inside >= start + needed;
    }

    /// <summary>Hears that the row has another item.</summary>
    internal void OnOtherItem() => _hasOtherItem = true;

    /// <summary>Finds out how high the cells are, and how wide those of a column are whose width goes by its content.</summary>
    internal override SizeHints MeasureCells(MeasureContext context)
    {
        (_, _) = (VisualsVersion, Columns.Fits);
        var height = context.Sizes.Row;
        if (Columns.Places is not { } places)
        {
            return new SizeHints(context.RoundUp(new SizeF64(0, height)));
        }

        var (first, end) = Range;
        _isDrawn = false;
        for (var i = first; i < end; i++)
        {
            var (column, _, width) = places.Items[i];
            var isByContent = places.Items[i].IsByContent;
            var inset = GetInset(places.Items[i]);
            if (Find(column) is { } visual)
            {
                // What it wants to have, and then what it does with less.
                var (natural, room) = (context.Measure(visual, LayoutConstraints.Unbounded).Natural, Math.Max(0, width - inset - (2 * Side)));
                _needed = natural.Width;
                natural = natural.Width > room ? context.Measure(visual, new LayoutConstraints(room, double.PositiveInfinity)).Natural : natural;
                height = Math.Max(height, natural.Height + (ReferenceEquals(column, Edited) ? 0 : 2 * Above));
            }
            else if (isByContent)
            {
                Begin(i, 0, double.PositiveInfinity);
                ShowCell(column, new CellWriter(this));
            }
            else
            {
                continue;
            }

            if (isByContent && !ReferenceEquals(column, Edited))
            {
                // The levels have all the room that they want then.
                inset = inset > 0 ? TreeShape.GetIconStart(Row!.Tree!.GetStart(double.PositiveInfinity, Sizes), Sizes) - Side : 0;
                Tell(i, column, _needed + inset + (2 * Side));
            }
        }

        _hasOtherItem = false;

        return new SizeHints(context.RoundUp(new SizeF64(places.GetWidth(Part), height)));
    }

    /// <summary>Tells how wide a cell wants to be, unless it only came into view because somebody has scrolled.</summary>
    private void Tell(int index, DataGridColumn column, double width)
    {
        if (Row is null)
        {
            Columns.Tell(column, width);
            return;
        }

        ref var cell = ref GetCell(index);
        var isSettled = Columns.IsSettled(column);
        if (isSettled && !Columns.FollowsNewItems && (_hasOtherItem || double.IsNaN(cell.Ignored)))
        {
            cell.Ignored = width;
        }
        else if (width != cell.Ignored || !isSettled)
        {
            cell.Ignored = -1;
            Columns.TellCell(column, width);
        }
    }

    /// <inheritdoc/>
    internal override void ArrangeCells(ArrangeContext context)
    {
        _ = VisualsVersion;
        if (Columns.Places is not { } places)
        {
            return;
        }

        var start = places.GetLeft(Part);
        if (_spinner is not null)
        {
            // It is wider than the arrow.
            var index = places.IndexOf(Columns.TreeColumn);
            var target = index >= 0 ? TreeShape.GetArrowTarget(GetTreeStart(places.Items[index])!.Value, context.Bounds.Height, Sizes) : default;
            context.Arrange(_spinner, index >= 0 ? RectF64.FromSize(places.Items[index].Left - start + target.Left, 0, target.Width, target.Height) : default, HorizontalAlignment.Center, VerticalAlignment.Center);
        }

        foreach (var (column, visual) in _visuals)
        {
            var index = places.IndexOf(column);
            if (index < 0)
            {
                context.Arrange(visual, default);
                continue;
            }

            var place = places.Items[index];
            var isEdited = ReferenceEquals(column, Edited);
            var inset = GetInset(place);
            var side = isEdited ? 1 : Side;

            // The text of a field begins where the one of the cell has begun, and the arrow stays beside it.
            var before = inset > 0 && isEdited ? inset + Side - 2 : inset + side;
            var room = RectF64.FromSize(place.Left - start + before, 0, Math.Max(0, place.Width - before - side), context.Bounds.Height);
            context.Arrange(visual, room, isEdited ? HorizontalAlignment.Stretch : place.Align switch
            {
                TextAlign.Center => HorizontalAlignment.Center,
                TextAlign.End => HorizontalAlignment.End,
                _ => HorizontalAlignment.Start,
            }, VerticalAlignment.Center);
        }
    }

    /// <inheritdoc/>
    internal override void DrawCells(DrawContext context, CellRenderer renderer)
    {
        _ = VisualsVersion;
        if (Columns.Places is not { } places)
        {
            return;
        }

        var (first, end) = Range;
        var start = places.GetLeft(Part);
        for (var i = first; i < end; i++)
        {
            var (column, left, width) = places.Items[i];
            var inset = 0d;
            if (GetTreeStart(places.Items[i]) is { } arrow)
            {
                inset = TreeShape.GetIconStart(arrow, Sizes) - Side;
                if (_spinner is { IsShown: true })
                {
                    context.Draw(_spinner);
                }
                else if (Row!.Tree!.HasChildren && inset <= width)
                {
                    renderer.DrawArrow(this, context, Mirror(TreeShape.GetArrowPlace(arrow, context.Bounds.Height, Sizes).Offset(new SizeF64(left - start, 0))), Row!.Tree!.IsExpanded);
                }
            }

            if (Find(column) is { } visual)
            {
                context.Draw(visual);
            }
            else
            {
                Begin(i, left - start + inset + Side, left - start + width - Side);
                ShowCell(column, new CellWriter(this, renderer, context));
            }

            if (ReferenceEquals(column, Columns.Current) && Row is { ShowsCurrentCell: true } && !ReferenceEquals(column, Edited))
            {
                renderer.DrawCurrent(this, context, Mirror(RectF64.FromSize(left - start, 0, width, context.Bounds.Height)));
            }
        }

        if (Selected is { First: var from, End: var to } selected && from < to)
        {
            DrawSelected(context, renderer, places, selected);
        }
    }

    /// <summary>Draws the ground of the selected cells and their frame. The frame goes on beyond the edges where other rows or other parts of the row have the rest of it.</summary>
    private void DrawSelected(DrawContext context, CellRenderer renderer, ColumnPlaces places, in RowCells selected)
    {
        const double Beyond = 8;
        var (first, end) = places.GetRange(Part);
        var (from, to) = (Math.Max(first, selected.First), Math.Min(end, selected.End));
        if (from >= to)
        {
            return;
        }

        var (start, height) = (places.GetLeft(Part), context.Bounds.Height);
        var (left, right) = (places.Items[from].Left - start, places.Items[to - 1].Right - start);
        using var clip = context.Clipping(Mirror(new RectF64(left, 0, right, height)));
        if (selected.Active >= from && selected.Active < to)
        {
            // The current cell looks as if it was not selected, so everybody sees where the keys are.
            var active = places.Items[selected.Active];
            DrawGround(context, left, active.Left - start);
            DrawGround(context, active.Right - start, right);
        }
        else
        {
            DrawGround(context, left, right);
        }

        renderer.DrawSelectionFrame(this, context, Mirror(new RectF64(
            from > selected.First ? left - Beyond : left,
            selected.IsTop ? 0 : -Beyond,
            to < selected.End ? right + Beyond : right,
            selected.IsBottom ? height : height + Beyond)), isActive: true);

        void DrawGround(DrawContext context, double left, double right)
        {
            if (left < right)
            {
                renderer.DrawSelection(this, context, Mirror(new RectF64(left, 0, right, height)));
            }
        }
    }

    /// <inheritdoc/>
    internal override RectF64 Take(double width, double height, double gap)
    {
        if (!_isDrawn)
        {
            _needed += width + (_needed > 0 ? gap : 0);
            return default;
        }

        if (!_isCentered && _align == TextAlign.Center && Columns.Bind.Places.Peek()!.Items[_index].Column is var column)
        {
            // What comes after the mark stays beside it, so all of the cell is in the middle.
            var (index, (start, end)) = (_index, _room);
            Begin(index, 0, double.PositiveInfinity);
            ShowCell(column, new CellWriter(this));
            var needed = _needed;
            start += Math.Max(0, (end - start - needed) / 2);
            Begin(index, start, Math.Min(end, start + needed + .01));
            _isCentered = true;
        }

        var left = _room.Start;
        _room.Start += width + gap;
        var scale = SystemWindow!.Scale;
        return Mirror(RectF64.FromSize(Round(left, scale), Round((Bounds.Height - height) / 2, scale), width, height));
    }

    /// <inheritdoc/>
    internal override void AddText(ReadOnlySpan<char> text, TextKind kind, string? unit)
    {
        _needed += _needed > 0 ? CellWriter.Gap : 0;
        _needed += GetLines(text, kind, double.PositiveInfinity).Width + (unit is null ? 0 : UnitGap + GetUnit(unit).Width);
    }

    /// <inheritdoc/>
    internal override void DrawText(DrawContext context, ReadOnlySpan<char> text, TextKind kind, string? unit, ThemeColor color)
        => DrawText(context, text, new CellTextStyle { Kind = kind, Color = color }, unit);

    private void DrawText(DrawContext context, ReadOnlySpan<char> text, in CellTextStyle style, string? unit)
    {
        var after = unit is null ? null : GetUnit(unit);
        var unitWidth = after is null ? 0 : UnitGap + after.Width;
        var room = _room.End - _room.Start - unitWidth;
        if (room <= 0 || text.IsEmpty)
        {
            return;
        }

        var lines = GetLines(text, style.Kind, room, style.Weight);
        var free = Math.Max(0, room - lines.Width);
        var left = _room.Start + (style.Align ?? _align) switch
        {
            TextAlign.End => free,
            TextAlign.Center => free / 2,
            _ => 0,
        };
        var isOff = !IsEffectivelyEnabled;
        var top = (Bounds.Height - lines.Height) / 2;
        DrawLines(context, lines, left, top, isOff ? ThemeColor.InkOff : style.Color);
        if (after is not null)
        {
            // Both stand on the same line, also with styles of different sizes.
            var shift = lines.Lines is [var first, ..] && after.Lines is [var second, ..] ? first.Baseline - second.Baseline : 0;
            DrawLines(context, after, left + lines.Width + UnitGap, top + shift, isOff ? ThemeColor.InkOff : IsSelected ? ThemeColor.InkSoft : ThemeColor.InkFaint);
        }

        _room.Start = left + lines.Width + unitWidth + CellWriter.Gap;
    }

    /// <inheritdoc/>
    internal override void AddText(ReadOnlySpan<char> text, TextKind kind, ReadOnlySpan<char> detail)
    {
        _needed += _needed > 0 ? CellWriter.Gap : 0;
        _needed += Math.Max(GetLines(text, kind, double.PositiveInfinity).Width, detail.IsEmpty ? 0 : GetDetail(detail, double.PositiveInfinity).Width);
    }

    /// <inheritdoc/>
    internal override void DrawText(DrawContext context, ReadOnlySpan<char> text, TextKind kind, ThemeColor color, ReadOnlySpan<char> detail)
    {
        var room = _room.End - _room.Start;
        if (detail.IsEmpty || room <= 0)
        {
            DrawText(context, text, kind, unit: null, color);
            return;
        }

        var (first, second) = (GetLines(text, kind, room), GetDetail(detail, room));
        if (first.Height + second.Height > Bounds.Height)
        {
            DrawText(context, text, kind, unit: null, color);
            return;
        }

        var top = (Bounds.Height - first.Height - second.Height) / 2;
        var isOff = !IsEffectivelyEnabled;
        DrawLines(context, first, GetLeft(first), top, isOff ? ThemeColor.InkOff : color);
        DrawLines(context, second, GetLeft(second), top + first.Height, isOff ? ThemeColor.InkOff : IsSelected ? ThemeColor.InkSoft : ThemeColor.InkFaint);
        _room.Start += Math.Max(first.Width, second.Width) + CellWriter.Gap;

        double GetLeft(TextLines lines) => _room.Start + (Math.Max(0, room - lines.Width) * (_align switch
        {
            TextAlign.End => 1,
            TextAlign.Center => .5,
            _ => 0,
        }));
    }

    /// <inheritdoc/>
    internal override void AddText(ReadOnlySpan<char> text, in CellTextStyle style)
    {
        _needed += _needed > 0 ? CellWriter.Gap : 0;
        _needed += GetLines(text, style.Kind, double.PositiveInfinity, style.Weight).Width;
    }

    /// <inheritdoc/>
    internal override void DrawText(DrawContext context, ReadOnlySpan<char> text, in CellTextStyle style) => DrawText(context, text, style, unit: null);

    private void DrawLines(DrawContext context, TextLines lines, double left, double top, ThemeColor color)
    {
        // One line alone always starts at 0, also from right to left.
        var x = IsRightToLeft ? Bounds.Width - left - lines.Width : left;
        lines.Draw(context, new PointF64(x - (lines.Lines is [var line, ..] ? line.Left : 0), top), color);
    }

    private RectF64 Mirror(RectF64 place) => IsRightToLeft ? RectF64.FromSize(Bounds.Width - place.Right, place.Top, place.Width, place.Height) : place;

    private void Begin(int index, double start, double end)
    {
        (_index, _isDrawn, _isCentered, _room, _needed) = (index, double.IsFinite(end), false, (start, end), 0);
        var (column, usual) = (Columns.Bind.Places.Peek()!.Items[index].Column, Columns.Bind.Places.Peek()!.Items[index].Align);
        _source = Choose(column);
        _align = usual;
        if (!ReferenceEquals(_source, column))
        {
            // The grid does not know this one, so the cell itself hears of its changes.
            _source?.FollowLook();
            _align = column.Align ?? _source?.ShownAlign ?? usual;
        }
    }

    private Visual? Find(DataGridColumn column)
    {
        foreach (var (other, visual) in _visuals)
        {
            if (ReferenceEquals(other, column))
            {
                return visual;
            }
        }

        return null;
    }

    /// <summary>Gets the lines of the text of this cell. They are made anew only for another text or when there is too little room.</summary>
    private TextLines GetLines(ReadOnlySpan<char> text, TextKind kind, double maxWidth, int weight = 0) => Fill(ref GetCell(_index).Lines, text, kind, maxWidth, weight);

    private TextLines GetDetail(ReadOnlySpan<char> text, double maxWidth) => Fill(ref GetCell(_index).Detail, text, TextKind.Caption, maxWidth);

    /// <summary>Gets what is kept for a cell near the viewport.</summary>
    private ref Cell GetCell(int index)
    {
        var (first, end) = Columns.Bind.Places.Peek() is not { } places ? (index, index + 1) : IsFrozen ? places.GetRange(Part) : Columns.Bind.Reach.Peek();
        if (_cells.Length < end - first)
        {
            // The places of all change, so nobody knows any more what was where. The texts stay.
            var old = _cells;
            _cells = new Cell[(int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)(end - first))];
            for (var i = 0; i < _cells.Length; i++)
            {
                _cells[i] = new Cell { Index = -1, Lines = i < old.Length ? old[i].Lines : null, Detail = i < old.Length ? old[i].Detail : null };
            }
        }

        ref var cell = ref _cells[index & (_cells.Length - 1)];
        if (cell.Index != index)
        {
            (cell.Index, cell.Ignored) = (index, double.NaN);
        }

        return ref cell;
    }

    private TextLines GetUnit(string unit)
    {
        var column = _source!;
        var lines = column.UnitLines;
        column.UnitLines = Fill(ref lines, unit, TextKind.Code, double.PositiveInfinity);
        return column.UnitLines;
    }

    private TextLines Fill(ref TextLines? lines, ReadOnlySpan<char> text, TextKind kind, double maxWidth, int weight = 0)
    {
        var style = Sizes.GetText(kind == TextKind.Inherited ? TextKind.Body : kind);
        style = weight > 0 ? style with { Weight = weight } : style;
        style = style.IsCapitals ? style with { Language = UIStrings.Of(this).Language } : style;
        var look = new TextLook(style) { Rules = new TextRules { Wrapping = TextWrapping.NoWrap, MaxLines = 1, Trimming = TextTrimming.End } };
        maxWidth += RoundingTolerance / SystemWindow!.Scale;
        lines ??= new TextLines(isReusable: true);
        if (lines.Version == 0 || !lines.AreFor(text, look, maxWidth))
        {
            lines.Fill(SystemWindow.Application!.Texts, text, look, maxWidth, ++_version);
        }

        return lines;
    }

    /// <summary>Which cells of a row are selected.</summary>
    /// <param name="First">The place of the first column.</param>
    /// <param name="End">The place after the last one. With 0 no cell is selected.</param>
    /// <param name="Active">The place of the column to which the keys have gone when this is their row, or -1.</param>
    /// <param name="IsTop">Whether the row above is not selected.</param>
    /// <param name="IsBottom">Whether the row below is not selected.</param>
    internal readonly record struct RowCells(int First, int End, int Active, bool IsTop, bool IsBottom);

    /// <summary>What is kept for a cell.</summary>
    private struct Cell
    {
        /// <summary>The index of its column.</summary>
        public int Index;

        /// <summary>The lines of its text. Their memory is used again for another item and another column.</summary>
        public TextLines? Lines;

        /// <summary>The second line, when there was one.</summary>
        public TextLines? Detail;

        /// <summary>The width that it has wanted when nobody followed it, <see cref="double.NaN"/> when it is new, or -1.</summary>
        public double Ignored;
    }
}

/// <summary>The cells of a row with an item of a type.</summary>
internal sealed class DataGridCells<T>(DataGridRow row, GridColumns columns, ColumnPart part, State<T> item) : DataGridCells(row, columns, part)
{
    /// <summary>Gets the item of the row.</summary>
    public T Item => item.Value;

    public T PeekItem()
    {
        using var untracked = Run.Untracked();
        return item.Value;
    }

    private protected override DataGridColumn? Choose(DataGridColumn column) => ((DataGridColumn<T>)column).Choose(item.Value);

    private protected override void ShowCell(DataGridColumn column, in CellWriter cell) => ((DataGridColumn<T>)column).Show(item.Value, cell);

    private protected override Visual CreateVisual(DataGridColumn column) => ((DataGridColumn<T>)column).CreateVisual(item);
}
