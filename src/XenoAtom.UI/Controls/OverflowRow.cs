// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Visuals beside each other in one line. Those that have no room are left out, and the last visual stands for them, such as a button with a menu.</summary>
internal sealed partial class OverflowRow : Visual
{
    private readonly Visual _more;

    // Which of the visuals before the last one are there. The layout decides it.
    private bool[] _isShown = [];

    /// <param name="more">What stands for the visuals that are left out. It is only there when there are some.</param>
    public OverflowRow(Visual more) => AddChild(_more = more);

    /// <summary>Gets or sets the space between the visuals.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial double Spacing { get; set; }

    /// <summary>Gets what tells how much a visual is needed. The one with the smallest number goes first, and among the same ones the last. Without it the last one goes first.</summary>
    public Func<Visual, int>? GetImportance { get; init; }

    /// <summary>Gets all visuals, also those that are left out.</summary>
    public ReadOnlySpan<Visual> Items => Children[..^1];

    /// <summary>Gets whether some visuals are left out. A function that asks runs again when this changes.</summary>
    public bool HasLeftOut => ShownVersion >= 0 && Array.IndexOf(_isShown, false) >= 0;

    [Bindable(Kind = PropertyKind.Picture)]
    private partial int ShownVersion { get; set; }

    /// <summary>Adds a visual before the one that stands for the others.</summary>
    public void Add(Visual item) => InsertChild(UntrackedChildren.Length - 1, item);

    /// <inheritdoc/>
    internal override bool ShowsChild(Visual child)
    {
        _ = ShownVersion;
        if (ReferenceEquals(child, _more))
        {
            return HasLeftOut;
        }

        // One that was added since the last layout gets its place with the next one.
        var index = UntrackedChildren.IndexOf(child);
        return index < 0 || index >= _isShown.Length || _isShown[index];
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var spacing = context.Round(Spacing);
        double width = 0, height = 0;
        double? baseline = null;
        foreach (var item in Items)
        {
            var hints = context.Measure(item, new LayoutConstraints(double.PositiveInfinity, context.Constraints.MaxHeight));
            if (!item.IsCollapsed)
            {
                width += hints.Natural.Width + (width > 0 ? spacing : 0);
                height = Math.Max(height, hints.Natural.Height);
                baseline ??= hints.Baseline;
            }
        }

        var more = context.Measure(_more, LayoutConstraints.Unbounded).Natural;
        return new SizeHints
        {
            Min = new SizeF64(Math.Min(width, more.Width), height),
            Natural = new SizeF64(width, height),
            ShrinkX = 1,
            Baseline = baseline,
        };
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var items = Items;
        var (bounds, spacing) = (context.Bounds, context.Round(Spacing));
        var wasShown = _isShown;
        var isShown = wasShown.Length == items.Length ? wasShown : new bool[items.Length];
        var isChanged = !ReferenceEquals(isShown, wasShown);
        var width = GetWidth(context, items, spacing);

        // The least important ones go until the others fit beside what stands for them.
        var hasLeftOut = width > bounds.Width + RoundingTolerance;
        var room = hasLeftOut ? bounds.Width - context.Measure(_more, LayoutConstraints.Unbounded).Natural.Width - spacing : bounds.Width;
        using var buffer = new Helpers.PooledBuffer<bool>(items.Length);
        var next = buffer.Span[..items.Length];
        next.Fill(true);
        while (hasLeftOut && width > room + RoundingTolerance && FindLeast(items, next) is >= 0 and var least)
        {
            next[least] = false;
            width -= context.Measure(items[least], new LayoutConstraints(double.PositiveInfinity, bounds.Height)).Natural.Width + spacing;
        }

        if (isChanged || !next.SequenceEqual(isShown))
        {
            next.CopyTo(isShown);
            _isShown = isShown;
            ShownVersion = Bind.ShownVersion.Peek() + 1;
        }

        double left = 0;
        for (var i = 0; i < items.Length; i++)
        {
            if (!next[i] || items[i].IsCollapsed)
            {
                context.Arrange(items[i], default);
                continue;
            }

            Place(context, items[i], ref left, spacing);
        }

        if (hasLeftOut)
        {
            Place(context, _more, ref left, spacing);
        }
        else
        {
            context.Arrange(_more, default);
        }
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        _ = ShownVersion;
        var children = Children;
        for (var i = 0; i < children.Length - 1; i++)
        {
            if (i >= _isShown.Length || _isShown[i])
            {
                context.Draw(children[i]);
            }
        }

        if (HasLeftOut)
        {
            context.Draw(_more);
        }
    }

    private static void Place(ArrangeContext context, Visual child, ref double left, double spacing)
    {
        var width = context.Measure(child, new LayoutConstraints(double.PositiveInfinity, context.Bounds.Height)).Natural.Width;
        context.Arrange(child, RectF64.FromSize(left, 0, Math.Min(width, Math.Max(0, context.Bounds.Width - left)), context.Bounds.Height), HorizontalAlignment.Stretch, VerticalAlignment.Center);
        left += width + spacing;
    }

    private static double GetWidth(ArrangeContext context, ReadOnlySpan<Visual> items, double spacing)
    {
        double width = 0;
        foreach (var item in items)
        {
            var natural = context.Measure(item, new LayoutConstraints(double.PositiveInfinity, context.Bounds.Height)).Natural.Width;
            width += item.IsCollapsed ? 0 : natural + (width > 0 ? spacing : 0);
        }

        return width;
    }

    private int FindLeast(ReadOnlySpan<Visual> items, ReadOnlySpan<bool> isShown)
    {
        var (least, importance) = (-1, int.MaxValue);
        for (var i = items.Length - 1; i >= 0; i--)
        {
            if (isShown[i] && !items[i].IsCollapsed && (GetImportance?.Invoke(items[i]) ?? 0) is var own && own < importance)
            {
                (least, importance) = (i, own);
            }
        }

        return least;
    }
}
