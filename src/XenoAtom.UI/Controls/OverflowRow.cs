// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using XenoAtom.UI.Accessibility;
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
    private bool _showsMore;

    // Whether also one that stays the longest has no room.
    private bool _isTooNarrow;

    // What GetWidthWithoutGap says. It is empty while the visuals have just these widths.
    private double[] _widthsWithoutGap = [];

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

    /// <summary>
    /// Gets what tells how much a visual is needed. The one with the smallest number goes first, and among the same ones the last. One with <see cref="int.MaxValue"/> gets narrower
    /// first, and only goes when it has less room than its smallest size. Without this the last one goes first.
    /// </summary>
    public Func<Visual, int>? GetImportance { get; init; }

    /// <summary>Gets what tells whether the last visual can stand for one that is left out. Without this it can for each one. When it can for none of them, it is not there.</summary>
    public Func<Visual, bool>? CanStandFor { get; init; }

    /// <summary>Gets what tells whether the last visual is there also when it stands for no other one, because it has something of its own.</summary>
    public Func<bool>? KeepsMore { get; init; }

    /// <summary>Gets all visuals, also those that are left out.</summary>
    public ReadOnlySpan<Visual> Items => _more is null ? Children : Children[..^1];

    /// <summary>Gets <see cref="Items"/>, and nobody hears of a change.</summary>
    public ReadOnlySpan<Visual> UntrackedItems => _more is null ? UntrackedChildren : UntrackedChildren[..^1];

    /// <summary>Gets what the row is for a screen reader. By default it is nothing itself.</summary>
    public Role Role { get; init; }

    /// <summary>Gets or sets the visual that the pointer moves, or <see langword="null"/>. It is above the others, at <see cref="HeldLeft"/>, and they leave its place empty.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial Visual? Held { get; set; }

    /// <summary>Gets how many visuals are left out. Lines do not count.</summary>
    public int LeftOutCount
    {
        get
        {
            _ = ShownVersion;
            var items = Items;
            var count = 0;
            for (var i = 0; i < items.Length && i < _isShown.Length; i++)
            {
                count += _isShown[i] || items[i] is Rule || items[i].IsCollapsed ? 0 : 1;
            }

            return count;
        }
    }

    /// <summary>Gets whether the visual is there that stands for those that are left out. A function that asks runs again when this changes.</summary>
    public bool ShowsMore => ShownVersion >= 0 && _showsMore;

    [Bindable(Kind = PropertyKind.Picture)]
    private partial int ShownVersion { get; set; }

    /// <summary>Gets or sets the room that the others leave for one that comes: before which visual, and how wide. The count of the visuals is the end of the row.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial (int Index, double Width)? Gap { get; set; }

    // Where the held visual is, from the start of the line.
    [Bindable(Kind = PropertyKind.Content)]
    private partial double HeldLeft { get; set; }

    /// <summary>
    /// Gets or sets how wide the row was before the drag of something that can come into it, or <see langword="null"/> without one. What the drag shows can make the row wider or narrower, and
    /// <see cref="GetWidthWithoutGap"/> does not count this.
    /// </summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial double? WidthBefore { get; set; }

    /// <summary>Gets or sets how wide the visuals were at that time, or <see langword="null"/>. The row adds one that comes later, as wide as it is then.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial Dictionary<Visual, double>? WidthsBefore { get; set; }

    /// <summary>
    /// Gets how wide a visual is while no room is made for another one, and 0 for one that is left out then. A row that is full leaves out others for its gap, so what looks for the
    /// place of the gap asks this: the answer does not change by the gap, nor by the width that the row has during a drag.
    /// </summary>
    /// <param name="index">Which one of the <see cref="UntrackedItems"/>.</param>
    public double GetWidthWithoutGap(int index)
    {
        var item = UntrackedItems[index];
        return index < _widthsWithoutGap.Length ? _widthsWithoutGap[index] : (index >= _isShown.Length || _isShown[index]) && item.Bind.IsVisible.Peek() ? item.Bind.Size.Peek().Width : 0;
    }

    /// <summary>Adds a visual before the one that stands for the others.</summary>
    public new void Add(Visual item) => InsertChild(UntrackedChildren.Length - (_more is null ? 0 : 1), item);

    /// <inheritdoc/>
    internal override bool ShowsChild(Visual child)
    {
        _ = ShownVersion;
        if (ReferenceEquals(child, _more))
        {
            return _showsMore;
        }

        // One that was added since the last layout, or that has to stay from now on, gets its place with the next one.
        var index = UntrackedChildren.IndexOf(child);
        return index < 0 || index >= _isShown.Length || _isShown[index] || (!_isTooNarrow && GetImportance?.Invoke(child) == int.MaxValue);
    }

    /// <summary>Moves a visual to another place among the others.</summary>
    public void Move(int from, int to)
    {
        if (from == to)
        {
            return;
        }

        var children = UntrackedChildren;
        var copy = ArrayPool<Visual>.Shared.Rent(children.Length);
        var next = copy.AsSpan(0, children.Length);
        children.CopyTo(next);
        Shift(next, from, to);
        if (_isShown.Length > Math.Max(from, to))
        {
            Shift(_isShown, from, to);
        }

        if (_widthsWithoutGap.Length > Math.Max(from, to))
        {
            Shift(_widthsWithoutGap, from, to);
        }

        ReorderChildren(next);
        next.Clear();
        ArrayPool<Visual>.Shared.Return(copy);

        static void Shift<T>(Span<T> items, int from, int to)
        {
            var item = items[from];
            if (from < to)
            {
                items[(from + 1)..(to + 1)].CopyTo(items[from..]);
            }
            else
            {
                items[to..from].CopyTo(items[(to + 1)..]);
            }

            items[to] = item;
        }
    }

    /// <summary>Holds a visual at a place. When it covers more than the half of its neighbor, the two change their places.</summary>
    /// <param name="item">The visual.</param>
    /// <param name="left">Where it begins, from the start of the line.</param>
    public void MoveHeld(Visual item, double left)
    {
        // The places come from the widths, because more than one move can come before the next layout.
        var spacing = Visual.Round(Bind.Spacing.Peek(), SystemWindow!.Scale);
        var width = item.Bind.Size.Peek().Width;
        var place = 0d;
        var items = UntrackedItems;
        var index = items.IndexOf(item);
        for (var i = 0; i < index; i++)
        {
            place += IsInLine(i) ? GetWidth(i) + spacing : 0;
        }

        for (var next = Find(index, 1); next >= 0 && left + width > place + width + spacing + (GetWidth(next) / 2); next = Find(index, 1))
        {
            place += GetWidth(next) + spacing;
            Move(index, next);
            index = next;
        }

        for (var next = Find(index, -1); next >= 0 && left < place - spacing - (GetWidth(next) / 2); next = Find(index, -1))
        {
            place -= GetWidth(next) + spacing;
            Move(index, next);
            index = next;
        }

        (Held, HeldLeft) = (item, left);

        double GetWidth(int i) => UntrackedChildren[i].Bind.Size.Peek().Width;

        bool IsInLine(int i) => (i >= _isShown.Length || _isShown[i]) && UntrackedChildren[i].Bind.IsVisible.Peek();

        int Find(int from, int step)
        {
            var count = UntrackedItems.Length;
            for (var i = from + step; i >= 0 && i < count; i += step)
            {
                if (IsInLine(i))
                {
                    return i;
                }
            }

            return -1;
        }
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role;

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
        var hasBefore = false;
        for (var i = 0; i < items.Length; i++)
        {
            if (isShown[i] && !items[i].IsCollapsed)
            {
                width += context.Measure(items[i], new LayoutConstraints(double.PositiveInfinity, context.Constraints.MaxHeight)).Natural.Width + (hasBefore ? spacing : 0);
                hasBefore = true;
            }
        }

        width += Gap is var (_, gap) ? context.Round(gap) + spacing : 0;
        var more = _more is null ? default : context.Measure(_more, LayoutConstraints.Unbounded).Natural;
        if (KeepsMore?.Invoke() == true)
        {
            (width, height) = (width + more.Width + (hasBefore ? spacing : 0), Math.Max(height, more.Height));
        }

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
        var (gapIndex, gap) = Gap is var (at, wanted) ? (at, Math.Min(context.Round(wanted), bounds.Width / 2)) : (-1, 0);
        SetWidthsWithoutGap(context, items, next, spacing, gapIndex >= 0);
        var (room, hasLeftOut, showsMore, isTooNarrow) = Choose(context, items, next, bounds.Width, spacing, gapIndex >= 0 ? gap + spacing : 0);
        if (hasLeftOut != _hasLeftOut || showsMore != _showsMore || isTooNarrow != _isTooNarrow || !next.SequenceEqual(_isShown))
        {
            _isShown = _isShown.Length == items.Length ? _isShown : new bool[items.Length];
            next.CopyTo(_isShown);
            (_hasLeftOut, _showsMore, _isTooNarrow) = (hasLeftOut, showsMore, isTooNarrow);
            ShownVersion = Bind.ShownVersion.Peek() + 1;
        }

        // One that stays the longest gets narrower, and what stands for the others keeps its room.
        double left = 0;
        var (held, end) = (Held, room);
        for (var i = 0; i < items.Length; i++)
        {
            LeaveGap(i);
            if (!next[i] || items[i].IsCollapsed)
            {
                context.Arrange(items[i], default);
                continue;
            }

            var start = left;
            Place(context, items[i], ref left, end, spacing);
            if (ReferenceEquals(items[i], held))
            {
                var length = Math.Min(left - spacing, end) - start;
                Arrange(context, held, Math.Clamp(context.Round(HeldLeft), 0, Math.Max(0, end - length)), length);
            }
        }

        LeaveGap(items.Length);
        if (_more is null)
        {
            return;
        }

        if (showsMore)
        {
            Place(context, _more, ref left, bounds.Width, spacing);
        }
        else
        {
            context.Arrange(_more, default);
        }

        void LeaveGap(int index)
        {
            left += index == gapIndex ? gap + spacing : 0;
        }
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        _ = ShownVersion;
        var items = Items;
        var held = Held;
        for (var i = 0; i < items.Length; i++)
        {
            if ((i >= _isShown.Length || _isShown[i]) && !ReferenceEquals(items[i], held))
            {
                context.Draw(items[i]);
            }
        }

        if (held is not null)
        {
            context.Draw(held);
        }

        if (_showsMore)
        {
            context.Draw(_more!);
        }
    }

    /// <summary>Decides which visuals are there.</summary>
    /// <param name="context">The arrange of the row.</param>
    /// <param name="items">The visuals.</param>
    /// <param name="next">Gets which ones are there.</param>
    /// <param name="all">How wide the row is.</param>
    /// <param name="spacing">The space between them.</param>
    /// <param name="taken">What the gap takes.</param>
    /// <param name="widths">How wide some of the visuals count, or <see langword="null"/>.</param>
    /// <returns>Where they end, and what else the row has to know.</returns>
    private (double Room, bool HasLeftOut, bool ShowsMore, bool IsTooNarrow) Choose(ArrangeContext context, ReadOnlySpan<Visual> items, Span<bool> next, double all, double spacing, double taken, Dictionary<Visual, double>? widths = null)
    {
        next.Fill(true);
        SetRules(items, next);
        var width = GetWidth(context, items, next, spacing, widths) + taken;

        // The least important ones go until the others fit beside what stands for them.
        var keepsMore = KeepsMore?.Invoke() == true;
        var forMore = _more is null ? 0 : context.Measure(_more, LayoutConstraints.Unbounded).Natural.Width + spacing;
        var hasLeftOut = !FitsInto(width, keepsMore && width > 0 ? all - forMore : all);
        var showsMore = keepsMore || (hasLeftOut && CanStandForSome(items));
        var room = showsMore ? all - forMore : all;
        if (hasLeftOut)
        {
            LeaveOut(context, items, next, spacing, width - taken, room - taken, widths);
            width = GetWidth(context, items, next, spacing, widths) + taken;
        }

        if (showsMore && !keepsMore && !LeavesOut(items, next) && FitsInto(GetWidth(context, items, next, spacing, ofMin: true), all))
        {
            // Only one is there, and it gets narrower. Nothing has to stand for others.
            (showsMore, room) = (false, all);
        }

        var isTooNarrow = showsMore && !FitsInto(width, room) && !FitsInto(GetWidth(context, items, next, spacing, ofMin: true), room);
        if (isTooNarrow)
        {
            next.Clear();
        }

        return (room, hasLeftOut, showsMore, isTooNarrow);
    }

    private void SetWidthsWithoutGap(ArrangeContext context, ReadOnlySpan<Visual> items, Span<bool> next, double spacing, bool hasGap)
    {
        var (before, widths) = (WidthBefore, WidthsBefore);
        if (!hasGap && before is null)
        {
            _widthsWithoutGap = [];
            return;
        }

        var room = Choose(context, items, next, before ?? context.Bounds.Width, spacing, taken: 0, widths).Room;
        _widthsWithoutGap = _widthsWithoutGap.Length == items.Length ? _widthsWithoutGap : new double[items.Length];
        var left = 0d;
        for (var i = 0; i < items.Length; i++)
        {
            var isThere = next[i] && !items[i].IsCollapsed;
            _widthsWithoutGap[i] = isThere ? Math.Min(GetNatural(context, items[i], widths), Math.Max(0, room - left)) : 0;
            left += isThere ? _widthsWithoutGap[i] + spacing : 0;
        }
    }

    private static void Place(ArrangeContext context, Visual child, ref double left, double end, double spacing)
    {
        var width = context.Measure(child, new LayoutConstraints(double.PositiveInfinity, context.Bounds.Height)).Natural.Width;
        width = Math.Min(width, Math.Max(0, end - left));
        Arrange(context, child, left, width);
        left += width + spacing;
    }

    private static void Arrange(ArrangeContext context, Visual child, double left, double width)
        => context.Arrange(child, RectF64.FromSize(left, 0, width, context.Bounds.Height), HorizontalAlignment.Stretch, VerticalAlignment.Center);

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

    private static double GetNatural(ArrangeContext context, Visual item, Dictionary<Visual, double>? widths)
    {
        if (widths is not null && widths.TryGetValue(item, out var known))
        {
            return known;
        }

        var width = context.Measure(item, new LayoutConstraints(double.PositiveInfinity, context.Bounds.Height)).Natural.Width;
        widths?.Add(item, width);
        return width;
    }

    private static double GetWidth(ArrangeContext context, ReadOnlySpan<Visual> items, ReadOnlySpan<bool> isShown, double spacing, Dictionary<Visual, double>? widths = null, bool ofMin = false)
    {
        var (width, hasBefore) = (0d, false);
        for (var i = 0; i < items.Length; i++)
        {
            if (isShown[i] && !items[i].IsCollapsed)
            {
                width += (ofMin ? context.Measure(items[i], new LayoutConstraints(double.PositiveInfinity, context.Bounds.Height)).Min.Width : GetNatural(context, items[i], widths)) + (hasBefore ? spacing : 0);
                hasBefore = true;
            }
        }

        return width;
    }

    /// <summary>Gets whether one of the visuals can be left out for the last one. Those that cannot go after all others, so one that can is among those that are left out.</summary>
    private bool CanStandForSome(ReadOnlySpan<Visual> items)
    {
        if (_more is null || CanStandFor is not { } canStandFor)
        {
            return _more is not null;
        }

        foreach (var item in items)
        {
            if (!item.IsCollapsed && canStandFor(item))
            {
                return true;
            }
        }

        return false;
    }

    private static bool LeavesOut(ReadOnlySpan<Visual> items, ReadOnlySpan<bool> isShown)
    {
        for (var i = 0; i < items.Length; i++)
        {
            if (!isShown[i] && items[i] is not Rule && !items[i].IsCollapsed)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Leaves out visuals until the others fit: the least important ones first, and among the same ones the last.</summary>
    private void LeaveOut(ArrangeContext context, ReadOnlySpan<Visual> items, Span<bool> isShown, double spacing, double width, double room, Dictionary<Visual, double>? widths)
    {
        // One that cannot go has the largest number.
        using var buffer = new Helpers.PooledBuffer<int>(items.Length);
        var importances = buffer.Span[..items.Length];
        var hasRules = false;
        for (var i = 0; i < items.Length; i++)
        {
            var isRule = items[i] is Rule;
            hasRules |= isRule;
            importances[i] = isRule || items[i].IsCollapsed ? int.MaxValue : GetImportance?.Invoke(items[i]) ?? 0;
        }

        // One pass for all of the same importance. A row can have hundreds of tabs, and looking at all of them for each one that goes takes milliseconds.
        while (!FitsInto(width, room) && GetLeast(importances) is < int.MaxValue and var least)
        {
            for (var i = items.Length - 1; i >= 0 && !FitsInto(width, room); i--)
            {
                if (importances[i] != least)
                {
                    continue;
                }

                (importances[i], isShown[i]) = (int.MaxValue, false);
                if (hasRules)
                {
                    SetRules(items, isShown);
                    width = GetWidth(context, items, isShown, spacing, widths);
                }
                else
                {
                    width -= GetNatural(context, items[i], widths) + spacing;
                }
            }
        }

        static int GetLeast(ReadOnlySpan<int> importances)
        {
            var least = int.MaxValue;
            foreach (var importance in importances)
            {
                least = Math.Min(least, importance);
            }

            return least;
        }
    }
}
