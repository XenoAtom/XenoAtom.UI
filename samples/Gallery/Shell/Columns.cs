// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Rendering;

namespace Gallery.Shell;

/// <summary>Puts visuals into rows of equal columns, as many as there is room for. All visuals of a row begin at the same height.</summary>
internal sealed partial class Columns : Flow
{
    /// <summary>Gets or sets the least width of a column with texts of 100 %. Larger texts need more. With 0, the default, there is one column.</summary>
    [Bindable]
    public partial double ColumnWidth { get; set; }

    /// <summary>Gets or sets whether a few visuals leave the other columns empty. So the tiles of several groups have one size. Otherwise they share the whole width.</summary>
    [Bindable]
    public partial bool IsTiled { get; set; }

    /// <summary>Gets or sets the distance between two columns.</summary>
    [Bindable]
    public partial double Spacing { get; set; }

    /// <summary>Gets or sets the distance between two rows.</summary>
    [Bindable]
    public partial double LineSpacing { get; set; }

    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var (spacing, lineSpacing) = (context.Round(Spacing), context.Round(LineSpacing));
        var count = Count();
        var room = Clean(context.Constraints.MaxWidth);
        var least = GetLeast(context.Sizes);
        if (double.IsInfinity(room))
        {
            // Nobody says how wide it can be: one row, or one column when there are no others.
            foreach (var child in Children)
            {
                least = Math.Max(least, context.Measure(child, LayoutConstraints.Unbounded).Natural.Width);
            }

            room = ColumnWidth > 0 ? Math.Max(0, (count * (least + spacing)) - spacing) : least;
        }

        var columns = FindColumns(room, least, spacing, count);
        var width = FindWidth(room, columns, spacing, context.Round((room + spacing) / columns), context.Round(((room + spacing) / columns) - (.5 / Window!.Scale)));
        double height = 0, row = 0, smallest = 0;
        var i = 0;
        foreach (var child in Children)
        {
            if (child.IsCollapsed)
            {
                continue;
            }

            var (left, right) = GetColumn(i % columns, columns, width, room, spacing);
            var hints = context.Measure(child, new LayoutConstraints(right - left, double.PositiveInfinity));
            smallest = Math.Max(smallest, hints.ShrinkX > 0 ? hints.Min.Width : hints.Natural.Width);
            if (i++ % columns == 0)
            {
                height += row + (i > 1 ? lineSpacing : 0);
                row = 0;
            }

            row = Math.Max(row, hints.Natural.Height);
        }

        // With less room there can be fewer columns. So the answer says that it needs all of it, and is not used for less.
        var size = new SizeF64(Math.Max(0, room), height + row);
        return new SizeHints(size) { Min = new SizeF64(Math.Min(smallest, size.Width), size.Height), GrowX = 1, ShrinkX = 1 };
    }

    protected override void OnArrange(ArrangeContext context)
    {
        var (spacing, lineSpacing, room) = (context.Round(Spacing), context.Round(LineSpacing), Clean(context.Bounds.Width));
        var columns = FindColumns(room, GetLeast(context.Sizes), spacing, Count());
        var width = FindWidth(room, columns, spacing, context.Round((room + spacing) / columns), context.Round(((room + spacing) / columns) - (.5 / Window!.Scale)));
        FlowInto(columns);
        double top = 0;
        var children = Children;
        for (var start = 0; start < children.Length;)
        {
            // First the height of the row, then the places in it.
            double height = 0;
            var (end, column) = (start, 0);
            for (; end < children.Length && column < columns; end++)
            {
                if (!children[end].IsCollapsed)
                {
                    var (left, right) = GetColumn(column++, columns, width, room, spacing);
                    height = Math.Max(height, context.Measure(children[end], new LayoutConstraints(right - left, double.PositiveInfinity)).Natural.Height);
                }
            }

            column = 0;
            foreach (var child in children[start..end])
            {
                var (left, right) = child.IsCollapsed ? default : GetColumn(column++, columns, width, room, spacing);
                context.Arrange(child, new RectF64(left, top, right, top + height), HorizontalAlignment.Stretch, VerticalAlignment.Top);
            }

            top += height + lineSpacing;
            start = end;
        }
    }

    private double GetLeast(ThemeSizes sizes) => ColumnWidth * Math.Max(1, sizes.TextScale);

    private int FindColumns(double room, double least, double spacing, int count)
    {
        var fitting = ColumnWidth > 0 ? (int)Math.Clamp((room + spacing) / (least + spacing), 1, 1000) : 1;
        return IsTiled ? fitting : Math.Clamp(count, 1, fitting);
    }

    /// <summary>Gets the width of a column with the space behind it: the nearest one on pixels, or the one below it when that is too much for all of them.</summary>
    private static double FindWidth(double room, int columns, double spacing, double nearest, double lower) => nearest * columns > room + spacing + 1e-3 ? lower : nearest;

    /// <summary>Gets the edges of a column. The last one ends with the row.</summary>
    private static (double Left, double Right) GetColumn(int column, int columns, double width, double room, double spacing)
        => (column * width, column == columns - 1 ? room : ((column + 1) * width) - spacing);

    private int Count()
    {
        var count = 0;
        foreach (var child in Children)
        {
            count += child.IsCollapsed ? 0 : 1;
        }

        return count;
    }
}
