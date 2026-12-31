// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Controls;

/// <summary>Puts visuals at its edges, and the rest in the middle: the frame of a window with its bars.</summary>
/// <remarks>
/// <para>
/// The visuals at the edges get their places in the order in which they were added. Each one takes the whole length of its edge that is left, and as
/// much from there to the middle as it asks for. So with <c>new DockLayout().Top(bar).Left(rail)</c> the bar goes over the whole width, and the rail is
/// below it. An edge can have several visuals: the first one is the outermost.
/// </para>
/// <para>
/// The center gets what is left, in both directions. With too little room it is the first that gets smaller, down to nothing. Then the visuals at the
/// edges that were added last get what the others leave.
/// </para>
/// <para>
/// All visuals fill their places, unless their alignment says otherwise. The layout itself fills its room too, as a <see cref="ScrollViewer"/> and a
/// <see cref="Splitter"/> do. With <see cref="HorizontalAlignment.Auto"/> and <see cref="VerticalAlignment.Auto"/> as its own alignment it is only as large
/// as it needs to be, unless the center grows.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// new DockLayout().Top(bar).Left(pages).Center(new ScrollViewer(content))
/// </code>
/// </example>
public sealed partial class DockLayout : Panel
{
    // It does not keep a visual that has left the layout.
    private readonly ConditionalWeakTable<Visual, StrongBox<Edge>> _edges = new();
    private int _version;

    /// <summary>Initializes a new instance of the <see cref="DockLayout"/> class that fills its room.</summary>
    public DockLayout()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
    }

    private enum Edge
    {
        None,
        Left,
        Top,
        Right,
        Bottom,
    }

    [Bindable(Kind = PropertyKind.Content)]
    private partial int EdgesVersion { get; set; }

    /// <summary>Puts a visual at the left edge. One that is in this layout already moves there and keeps its place in the order.</summary>
    /// <param name="visual">The visual.</param>
    /// <returns>The layout.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="visual"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="visual"/> is a window, or is around this layout.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="visual"/> is in another visual, or belongs to another app.</exception>
    public DockLayout Left(Visual visual) => Dock(visual, Edge.Left);

    /// <summary>Puts a visual at the upper edge. One that is in this layout already moves there and keeps its place in the order.</summary>
    /// <inheritdoc cref="Left"/>
    public DockLayout Top(Visual visual) => Dock(visual, Edge.Top);

    /// <summary>Puts a visual at the right edge. One that is in this layout already moves there and keeps its place in the order.</summary>
    /// <inheritdoc cref="Left"/>
    public DockLayout Right(Visual visual) => Dock(visual, Edge.Right);

    /// <summary>Puts a visual at the lower edge. One that is in this layout already moves there and keeps its place in the order.</summary>
    /// <inheritdoc cref="Left"/>
    public DockLayout Bottom(Visual visual) => Dock(visual, Edge.Bottom);

    /// <summary>Puts a visual in the middle. Several are on top of each other, and the last one is in front.</summary>
    /// <remarks>It does not matter whether it is added before or after those at the edges.</remarks>
    /// <inheritdoc cref="Left"/>
    public DockLayout Center(Visual visual) => Dock(visual, Edge.None);

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var padding = context.Round(Padding);
        var room = context.Constraints.Deflate(padding);
        var children = Children;
        double usedX = 0, usedY = 0, usedMinX = 0, usedMinY = 0, growX = 0, growY = 0, shrinkX = 0, shrinkY = 0;
        SizeF64 min = default, natural = default;
        var dependsOnHeight = false;
        foreach (var child in children)
        {
            var edge = GetEdge(child);
            if (edge == Edge.None)
            {
                continue;
            }

            var hints = context.Measure(child, GetRest());
            if (child.IsCollapsed)
            {
                continue;
            }

            dependsOnHeight |= hints.WidthDependsOnHeight;

            // An edge gets its natural size, and only gives something up when all the room is not enough.
            var item = child.GetFlexItem(hints, isVertical: edge is Edge.Top or Edge.Bottom);
            var smallest = item.Shrink > 0 ? item.Min : item.Natural;
            if (edge is Edge.Left or Edge.Right)
            {
                usedX += item.Natural;
                usedMinX += smallest;
                shrinkX = Math.Max(shrinkX, item.Shrink);
                Include(new SizeF64(0, hints.Smallest.Height), new SizeF64(0, hints.Natural.Height));
                (growY, shrinkY) = (Math.Max(growY, hints.GrowY), Math.Max(shrinkY, hints.ShrinkY));
            }
            else
            {
                usedY += item.Natural;
                usedMinY += smallest;
                shrinkY = Math.Max(shrinkY, item.Shrink);
                Include(new SizeF64(hints.Smallest.Width, 0), new SizeF64(hints.Natural.Width, 0));
                (growX, shrinkX) = (Math.Max(growX, hints.GrowX), Math.Max(shrinkX, hints.ShrinkX));
            }
        }

        foreach (var child in children)
        {
            if (GetEdge(child) != Edge.None)
            {
                continue;
            }

            var hints = context.Measure(child, GetRest());
            if (!child.IsCollapsed)
            {
                dependsOnHeight |= hints.WidthDependsOnHeight;

                // It shares the room with the edges in both directions.
                var (x, y) = (child.GetFlexItem(hints, isVertical: false), child.GetFlexItem(hints, isVertical: true));
                Include(new SizeF64(x.Shrink > 0 ? x.Min : x.Natural, y.Shrink > 0 ? y.Min : y.Natural), hints.Natural);
                (growX, growY) = (Math.Max(growX, x.Grow), Math.Max(growY, y.Grow));
                (shrinkX, shrinkY) = (Math.Max(shrinkX, x.Shrink), Math.Max(shrinkY, y.Shrink));
            }
        }

        return new SizeHints
        {
            Min = min,
            Natural = natural,
            GrowX = growX,
            GrowY = growY,
            ShrinkX = shrinkX,
            ShrinkY = shrinkY,
            WidthDependsOnHeight = dependsOnHeight,
        }.Inflate(padding);

        LayoutConstraints GetRest() => new(Math.Max(0, room.MaxWidth - usedX), Math.Max(0, room.MaxHeight - usedY));

        // A visual needs its size and that of the edges around it.
        void Include(SizeF64 itsMin, SizeF64 itsNatural)
        {
            min = SizeF64.Max(min, new SizeF64(usedMinX, usedMinY) + itsMin);
            natural = SizeF64.Max(natural, new SizeF64(usedX, usedY) + itsNatural);
        }
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var rest = context.Bounds.Deflate(context.Round(Padding));
        var children = Children;
        foreach (var child in children)
        {
            var edge = GetEdge(child);
            if (edge == Edge.None)
            {
                continue;
            }

            // It is empty for one that is not visible.
            var size = context.Measure(child, new LayoutConstraints(rest.Size)).Natural;
            var (width, height) = (Math.Min(size.Width, rest.Width), Math.Min(size.Height, rest.Height));
            var (left, top, right, bottom) = (rest.Left, rest.Top, rest.Right, rest.Bottom);
            (var place, rest) = edge switch
            {
                Edge.Left => (new RectF64(left, top, left + width, bottom), new RectF64(left + width, top, right, bottom)),
                Edge.Top => (new RectF64(left, top, right, top + height), new RectF64(left, top + height, right, bottom)),
                Edge.Right => (new RectF64(right - width, top, right, bottom), new RectF64(left, top, right - width, bottom)),
                _ => (new RectF64(left, bottom - height, right, bottom), new RectF64(left, top, right, bottom - height)),
            };
            context.Arrange(child, place, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        foreach (var child in children)
        {
            if (GetEdge(child) == Edge.None)
            {
                context.Arrange(child, rest, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            }
        }
    }

    private DockLayout Dock(Visual visual, Edge edge)
    {
        ArgumentNullException.ThrowIfNull(visual);
        VerifyAccess();
        if (!ReferenceEquals(visual.Parent, this))
        {
            Add(visual);
        }

        _edges.GetOrCreateValue(visual).Value = edge;
        EdgesVersion = ++_version;
        return this;
    }

    /// <summary>Gets when a visual is read: what is at the start and above, then the center, then what is at the end and below, from the inside to the outside.</summary>
    /// <param name="visual">The visual.</param>
    /// <param name="index">Its place among the children.</param>
    internal long GetReadingPlace(Visual visual, int index) => GetEdge(visual) switch
    {
        Edge.Left or Edge.Top => index,
        Edge.None => (1L << 32) + index,
        _ => (3L << 32) - index,
    };

    /// <summary>Gets the edge of a visual. One that came with <see cref="Panel.Add"/> is in the center.</summary>
    private Edge GetEdge(Visual visual)
    {
        _ = EdgesVersion;
        return _edges.TryGetValue(visual, out var edge) ? edge.Value : Edge.None;
    }
}
