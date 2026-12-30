// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Rendering;

namespace Gallery.Shell;

/// <summary>Two visuals: the second one stands beside the first one when both have enough room, and otherwise below it.</summary>
internal sealed partial class Beside : Flow
{
    private readonly Visual _first;
    private readonly Visual _second;

    public Beside(Visual first, Visual second)
    {
        (_first, _second) = (first, second);
        Add(first);
        Add(second);
    }

    /// <summary>Gets or sets the least width of each one while they stand beside each other, with texts of 100 %. Larger texts need more.</summary>
    [Bindable]
    public partial double ColumnWidth { get; set; }

    /// <summary>Gets or sets the width that the second one gets at most, with texts of 100 %. The first one has the rest.</summary>
    [Bindable]
    public partial double SecondWidth { get; set; } = double.PositiveInfinity;

    /// <summary>Gets or sets the distance between them.</summary>
    [Bindable]
    public partial double Spacing { get; set; }

    /// <summary>Gets or sets whether a line stands between them.</summary>
    [Bindable]
    public partial bool HasLine { get; set; }

    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var spacing = IsAlone ? 0 : context.Round(Spacing);
        var scale = Math.Max(1, context.Sizes.TextScale);
        var room = Clean(double.IsInfinity(context.Constraints.MaxWidth) ? (2 * ColumnWidth * scale) + spacing : context.Constraints.MaxWidth);
        var second = context.Round(FindSecond(room, spacing, scale));
        var a = context.Measure(_first, new LayoutConstraints(second > 0 ? room - spacing - second : room, double.PositiveInfinity));
        var b = context.Measure(_second, new LayoutConstraints(second > 0 ? second : room, double.PositiveInfinity));
        var smallest = Math.Max(a.ShrinkX > 0 ? a.Min.Width : a.Natural.Width, b.ShrinkX > 0 ? b.Min.Width : b.Natural.Width);

        // With less room they can stand below each other. So the answer says that it needs all of it, and is not used for less.
        var height = second > 0 ? Math.Max(a.Natural.Height, b.Natural.Height) : a.Natural.Height + spacing + b.Natural.Height;
        return new SizeHints(new SizeF64(room, height)) { Min = new SizeF64(Math.Min(smallest, room), height), GrowX = 1, ShrinkX = 1 };
    }

    protected override void OnArrange(ArrangeContext context)
    {
        var (spacing, size) = (IsAlone ? 0 : context.Round(Spacing), new SizeF64(Clean(context.Bounds.Width), context.Bounds.Height));
        var second = context.Round(FindSecond(size.Width, spacing, Math.Max(1, context.Sizes.TextScale)));
        FlowInto(second > 0 ? 2 : 1);
        if (second > 0)
        {
            context.Arrange(_first, RectF64.FromSize(0, 0, size.Width - spacing - second, size.Height), HorizontalAlignment.Stretch, VerticalAlignment.Top);
            context.Arrange(_second, RectF64.FromSize(size.Width - second, 0, second, size.Height), HorizontalAlignment.Stretch, VerticalAlignment.Top);
        }
        else
        {
            var height = context.Measure(_first, new LayoutConstraints(size.Width, double.PositiveInfinity)).Natural.Height;
            context.Arrange(_first, RectF64.FromSize(0, 0, size.Width, height), HorizontalAlignment.Stretch, VerticalAlignment.Top);
            context.Arrange(_second, new RectF64(0, height + spacing, size.Width, size.Height), HorizontalAlignment.Stretch, VerticalAlignment.Top);
        }
    }

    protected override void OnRender(DrawContext context)
    {
        base.OnRender(context);
        if (HasLine && !IsAlone)
        {
            // In the middle of the space, and on whole pixels.
            var (size, first, place, scale) = (context.Bounds.Size, _first.Position, _second.Position, Window!.Scale);
            var isBeside = place.X >= first.X + _first.Size.Width || first.X >= place.X + _second.Size.Width;
            var line = Round(1);
            var before = Math.Floor((Round(Spacing) - line) * scale / 2) / scale;
            context.Fill(
                !isBeside ? RectF64.FromSize(0, place.Y - before - line, size.Width, line)
                : RectF64.FromSize(IsRightToLeft ? place.X + _second.Size.Width + before : place.X - before - line, 0, line, size.Height),
                ThemeColor.Line);

            double Round(double length) => Math.Round(length * scale, MidpointRounding.AwayFromZero) / scale;
        }
    }

    /// <summary>Gets whether one of them, or both, take no room.</summary>
    private bool IsAlone => _first.IsCollapsed || _second.IsCollapsed;

    /// <summary>Gets the width of the second one, or 0 when it stands below.</summary>
    private double FindSecond(double room, double spacing, double scale)
        => IsAlone || room < Clean((2 * ColumnWidth * scale) + spacing) ? 0 : Math.Min((room - spacing) / 2, SecondWidth * scale);
}
