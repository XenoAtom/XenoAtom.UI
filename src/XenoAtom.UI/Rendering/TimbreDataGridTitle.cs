// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The title of a column in the design system Timbre: a small text in capitals, and an arrow when the items are sorted by it.</summary>
public class TimbreDataGridTitle : ControlRenderer<DataGridTitle>
{
    private const double Arrow = 12;
    private const double Gap = 2;

    /// <summary>Gets the renderer.</summary>
    public static TimbreDataGridTitle Default { get; } = new();

    /// <inheritdoc/>
    /// <remarks>The arrow always has its room, so that no title is cut off when somebody sorts.</remarks>
    public override SizeHints Measure(DataGridTitle control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var hints = context.Measure(control.Label, LayoutConstraints.Unbounded, TextKind.Overline);
        var size = context.RoundUp(new SizeF64(hints.Natural.Width + (2 * RowShape.Side) + Gap + Arrow, Math.Max(hints.Natural.Height, context.Sizes.Row)));
        control.TellWidth(size.Width);
        return new SizeHints(size);
    }

    /// <inheritdoc/>
    public override void Arrange(DataGridTitle control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (bounds, align) = (context.Bounds, control.Column.ShownAlign);
        var arrow = control.IsDescending is null ? 0 : Gap + Arrow;
        var room = Math.Max(0, bounds.Width - (2 * RowShape.Side));
        var width = Math.Min(Math.Max(0, room - arrow), context.Measure(control.Label, LayoutConstraints.Unbounded).Natural.Width);
        var free = room - width - arrow;
        var left = RowShape.Side + (align == TextAlign.End ? free : align == TextAlign.Center ? free / 2 : 0);
        context.Arrange(control.Label, RectF64.FromSize(left, 0, width, bounds.Height), HorizontalAlignment.Stretch, VerticalAlignment.Center);
    }

    /// <inheritdoc/>
    public override void Render(DataGridTitle control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (bounds, radius) = (context.Bounds, context.Theme.Sizes.ControlRadius);
        if (control.IsMoving || control.IsPressed || (control.IsHovered && control.Column.IsSortable))
        {
            context.Fill(bounds.Deflate(new InsetsF64(0, 2)), radius, control.IsMoving || control.IsPressed ? ThemeColor.Choice : ThemeColor.Hover);
        }

        var isEnabled = control.IsEffectivelyEnabled;
        context.Draw(control.Label, !isEnabled ? ThemeColor.InkOff : control.IsDescending is null ? ThemeColor.InkFaint : ThemeColor.InkSoft);
        if (control.IsDescending is { } isDescending)
        {
            var (position, size) = (control.Label.Position, control.Label.Size);
            var left = control.IsRightToLeft ? position.X - Gap - Arrow : position.X + size.Width + Gap;
            DrawArrow(control, context, RectF64.FromSize(left, (bounds.Height - Arrow) / 2, Arrow, Arrow), isDescending);
        }

        if (control.ShowsCurrent)
        {
            context.Outline(bounds.Deflate(1), radius, 1.5, ThemeColor.Accent);
        }
    }

    /// <summary>Draws the arrow of a column by which the items are sorted. One of several columns that comes later has a fainter one, and so has each until the order is there.</summary>
    /// <param name="control">The title.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the arrow.</param>
    /// <param name="isDescending">Whether the largest value comes first.</param>
    protected virtual void DrawArrow(DataGridTitle control, DrawContext context, RectF64 place, bool isDescending)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Icon(isDescending ? Icons.ChevronDown : Icons.ChevronUp, place, !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.SortNumber > 1 || control.IsArranging ? ThemeColor.InkFaint : ThemeColor.AccentInk);
    }

    /// <inheritdoc/>
    protected override void DrawFocus(DataGridTitle control, DrawContext context)
    {
    }
}
