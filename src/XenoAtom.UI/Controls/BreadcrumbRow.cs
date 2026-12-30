// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>
/// The parts of a <see cref="Breadcrumb"/> in one line. Without room those after the first one go, and one stands for them. The last one is where somebody is, so it stays, and is cut off when it is
/// alone too long.
/// </summary>
internal sealed partial class BreadcrumbRow : Panel
{
    // So much of the last part has to be seen before the first one goes too.
    private const double LeastOfLast = 60;

    private readonly BreadcrumbPart _more;
    private readonly List<BreadcrumbPart> _parts = [];

    // The parts from the first index on and before the second one are left out.
    private (int Start, int End) _hidden;

    // Whether there is room for the part that has them in its menu.
    private bool _showsMore;

    public BreadcrumbRow(BreadcrumbPart more) => AddChild(_more = more);

    /// <summary>Gets all parts, also those without room.</summary>
    public ReadOnlySpan<BreadcrumbPart> Parts => System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_parts);

    /// <summary>Gets whether some parts have no room, and are in a menu. A function that asks runs again when this changes.</summary>
    public bool ShowsMore => ShownVersion >= 0 && _showsMore;

    [Bindable(Kind = PropertyKind.Picture)]
    private partial int ShownVersion { get; set; }

    public void Add(BreadcrumbPart part)
    {
        // What stands for the others is the second one for the keys and for a reader, as it is for the eye.
        InsertChild(_parts.Count == 0 ? 0 : _parts.Count + 1, part);
        _parts.Add(part);
    }

    public void Remove(BreadcrumbPart part)
    {
        _parts.Remove(part);
        RemoveChild(part);
    }

    /// <inheritdoc/>
    internal override bool ShowsChild(Visual child)
    {
        _ = ShownVersion;
        return ReferenceEquals(child, _more) ? _showsMore : !IsHidden(_parts.IndexOf((BreadcrumbPart)child));
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.None;

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var (width, height, more) = (0d, 0d, 0d);
        foreach (var child in Children)
        {
            var size = context.Measure(child, new LayoutConstraints(double.PositiveInfinity, context.Constraints.MaxHeight)).Natural;
            (width, more) = ReferenceEquals(child, _more) ? (width, size.Width) : (width + size.Width, more);
            height = Math.Max(height, size.Height);
        }

        return new SizeHints { Min = new SizeF64(Math.Min(width, more + LeastOfLast), height), Natural = new SizeF64(width, height), ShrinkX = 1 };
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        _ = Children;
        var (room, count) = (context.Bounds.Width, _parts.Count);
        var width = 0d;
        foreach (var part in _parts)
        {
            width += GetWidth(context, part);
        }

        var hidden = (Start: 1, End: 1);
        if (width > room + RoundingTolerance && count > 1)
        {
            width += GetWidth(context, _more);
            while (hidden.End < count - 1 && width > room + RoundingTolerance)
            {
                width -= GetWidth(context, _parts[hidden.End++]);
            }

            var last = GetWidth(context, _parts[^1]);
            if (width - last + Math.Min(last, LeastOfLast) > room + RoundingTolerance)
            {
                hidden = (0, count - 1);
            }
            else if (hidden.End == 1)
            {
                // Only two, and the last one is cut off.
                width -= GetWidth(context, _more);
            }
        }

        // Where somebody is comes before the way out: without a place of its own, nobody could see that it has the keyboard.
        var hasMore = hidden.End > hidden.Start && (hidden.Start > 0 || room - GetWidth(context, _more) >= context.Measure(_parts[^1], new LayoutConstraints(double.PositiveInfinity, context.Bounds.Height)).Min.Width);
        if ((hidden, hasMore) != (_hidden, _showsMore))
        {
            (_hidden, _showsMore) = (hidden, hasMore);
            ShownVersion = Bind.ShownVersion.Peek() + 1;
        }

        var left = 0d;
        for (var i = 0; i < count; i++)
        {
            if (hasMore && i == hidden.Start)
            {
                Place(context, _more, ref left, GetWidth(context, _more));
            }

            if (IsHidden(i))
            {
                context.Arrange(_parts[i], default);
            }
            else
            {
                Place(context, _parts[i], ref left, Math.Min(GetWidth(context, _parts[i]), Math.Max(0, room - left)));
            }
        }

        if (!hasMore)
        {
            context.Arrange(_more, default);
        }
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        foreach (var child in Children)
        {
            if (ShowsChild(child))
            {
                context.Draw(child);
            }
        }
    }

    private static void Place(ArrangeContext context, BreadcrumbPart part, ref double left, double width)
    {
        context.Arrange(part, RectF64.FromSize(left, 0, width, context.Bounds.Height), HorizontalAlignment.Stretch, VerticalAlignment.Center);
        left += width;
    }

    private static double GetWidth(ArrangeContext context, BreadcrumbPart part) => context.Measure(part, new LayoutConstraints(double.PositiveInfinity, context.Bounds.Height)).Natural.Width;

    private bool IsHidden(int index) => index >= _hidden.Start && index < _hidden.End;
}
