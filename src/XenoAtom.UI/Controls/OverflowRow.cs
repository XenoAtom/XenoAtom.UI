// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>
/// Visuals beside each other in one line. Those that have no room are left out, and the last visual stands for them, such as a button with a menu. A <see cref="Rule"/> is
/// only there between two others.
/// </summary>
internal sealed partial class OverflowRow : Panel
{
    private readonly Visual? _more;

    // Which of the visuals before the last one are there. The layout decides it.
    private bool[] _isShown = [];
    private bool _hasLeftOut;

    /// <param name="more">What stands for the visuals that are left out, or <see langword="null"/>. It is only there when there are some.</param>
    public OverflowRow(Visual? more = null)
    {
        if (more is not null)
        {
            AddChild(_more = more);
        }
    }

    /// <summary>Gets or sets the space between the visuals.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial double Spacing { get; set; }

    /// <summary>Gets what tells how much a visual is needed. The one with the smallest number goes first, and among the same ones the last. Without it the last one goes first.</summary>
    public Func<Visual, int>? GetImportance { get; init; }

    /// <summary>Gets all visuals, also those that are left out.</summary>
    public ReadOnlySpan<Visual> Items => _more is null ? Children : Children[..^1];

    /// <summary>Gets whether some visuals are left out. A function that asks runs again when this changes.</summary>
    public bool HasLeftOut => ShownVersion >= 0 && _hasLeftOut;

    [Bindable(Kind = PropertyKind.Picture)]
    private partial int ShownVersion { get; set; }

    /// <summary>Adds a visual before the one that stands for the others.</summary>
    public new void Add(Visual item) => InsertChild(UntrackedChildren.Length - (_more is null ? 0 : 1), item);

    /// <inheritdoc/>
    internal override bool ShowsChild(Visual child)
    {
        _ = ShownVersion;
        if (ReferenceEquals(child, _more))
        {
            return _hasLeftOut;
        }

        // One that was added since the last layout gets its place with the next one.
        var index = UntrackedChildren.IndexOf(child);
        return index < 0 || index >= _isShown.Length || _isShown[index];
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var items = Items;
        var spacing = context.Round(Spacing);
        double width = 0, height = 0;
        double? baseline = null;
        using var buffer = new Helpers.PooledBuffer<bool>(items.Length);
        var isShown = buffer.Span[..items.Length];
        isShown.Fill(true);
        foreach (var item in items)
        {
            // This also tells whether it is collapsed.
            var hints = context.Measure(item, new LayoutConstraints(double.PositiveInfinity, context.Constraints.MaxHeight));
            if (!item.IsCollapsed)
            {
                height = Math.Max(height, hints.Natural.Height);
                baseline ??= hints.Baseline;
            }
        }

        SetRules(items, isShown);
        for (var i = 0; i < items.Length; i++)
        {
            if (isShown[i] && !items[i].IsCollapsed)
            {
                width += context.Measure(items[i], new LayoutConstraints(double.PositiveInfinity, context.Constraints.MaxHeight)).Natural.Width + (width > 0 ? spacing : 0);
            }
        }

        var more = _more is null ? default : context.Measure(_more, LayoutConstraints.Unbounded).Natural;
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
        using var buffer = new Helpers.PooledBuffer<bool>(items.Length);
        var next = buffer.Span[..items.Length];
        next.Fill(true);
        SetRules(items, next);
        var width = GetWidth(context, items, next, spacing);

        // The least important ones go until the others fit beside what stands for them.
        var hasLeftOut = width > bounds.Width + RoundingTolerance;
        var room = hasLeftOut && _more is not null ? bounds.Width - context.Measure(_more, LayoutConstraints.Unbounded).Natural.Width - spacing : bounds.Width;
        while (width > room + RoundingTolerance && FindLeast(items, next) is >= 0 and var least)
        {
            next[least] = false;
            SetRules(items, next);
            width = GetWidth(context, items, next, spacing);
        }

        if (hasLeftOut != _hasLeftOut || !next.SequenceEqual(_isShown))
        {
            _isShown = _isShown.Length == items.Length ? _isShown : new bool[items.Length];
            next.CopyTo(_isShown);
            _hasLeftOut = hasLeftOut;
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

        if (_more is null)
        {
            return;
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
        var items = Items;
        for (var i = 0; i < items.Length; i++)
        {
            if (i >= _isShown.Length || _isShown[i])
            {
                context.Draw(items[i]);
            }
        }

        if (_hasLeftOut && _more is not null)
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

    /// <summary>Takes out each line that has nothing before it or nothing after it, and the second of two that come together.</summary>
    private static void SetRules(ReadOnlySpan<Visual> items, Span<bool> isShown)
    {
        // The line that waits for something after it.
        var (rule, hasBefore) = (-1, false);
        for (var i = 0; i < items.Length; i++)
        {
            if (items[i] is Rule)
            {
                isShown[i] = false;
                rule = hasBefore && rule < 0 ? i : rule;
            }
            else if (isShown[i] && !items[i].IsCollapsed)
            {
                if (rule >= 0)
                {
                    isShown[rule] = true;
                }

                (rule, hasBefore) = (-1, true);
            }
        }
    }

    private static double GetWidth(ArrangeContext context, ReadOnlySpan<Visual> items, ReadOnlySpan<bool> isShown, double spacing)
    {
        double width = 0;
        for (var i = 0; i < items.Length; i++)
        {
            if (isShown[i] && !items[i].IsCollapsed)
            {
                width += context.Measure(items[i], new LayoutConstraints(double.PositiveInfinity, context.Bounds.Height)).Natural.Width + (width > 0 ? spacing : 0);
            }
        }

        return width;
    }

    private int FindLeast(ReadOnlySpan<Visual> items, ReadOnlySpan<bool> isShown)
    {
        var (least, importance) = (-1, int.MaxValue);
        for (var i = items.Length - 1; i >= 0; i--)
        {
            if (isShown[i] && items[i] is not Rule && !items[i].IsCollapsed && (GetImportance?.Invoke(items[i]) ?? 0) is var own && own < importance)
            {
                (least, importance) = (i, own);
            }
        }

        return least;
    }
}
