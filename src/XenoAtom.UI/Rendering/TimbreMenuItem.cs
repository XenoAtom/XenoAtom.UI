// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws an item of a menu as a row: a mark, the text, and at the end its keys or an arrow. The chosen one has the color of the accent.</summary>
public class TimbreMenuItem : ControlRenderer<MenuItem>
{
    private const double Gap = 9;
    private const double MarkSize = 14;

    // Between the text and the keys, beside the gap.
    private const double BeforeKeys = 16;

    /// <summary>Gets the renderer.</summary>
    public static TimbreMenuItem Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(MenuItem control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var padding = context.Round(GetPadding(control));
        padding = new InsetsF64(padding.Left, padding.Top, padding.Right + GetEnd(control, context), padding.Bottom);

        // A letter has the same width in each weight, so the row keeps its size.
        var label = context.Measure(control.Label, context.Constraints.Deflate(padding), control.IsFocused ? TextKind.LabelStrong : TextKind.Body);
        return (label.Inflate(padding) with { ShrinkX = 0, ShrinkY = 0 }).AtLeast(context.RoundUp(new SizeF64(0, context.Sizes.MenuRow)));
    }

    /// <inheritdoc/>
    public override void Arrange(MenuItem control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var place = context.Bounds.Deflate(context.Round(GetPadding(control)));
        context.Arrange(control.Label, place, HorizontalAlignment.Start, VerticalAlignment.Center);
        if (control.Keys is { } keys)
        {
            context.Arrange(keys, place, HorizontalAlignment.End, VerticalAlignment.Center);
        }
    }

    /// <inheritdoc/>
    public override void Render(MenuItem control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        var ink = GetInk(control);
        var isPlain = control.IsEffectivelyEnabled && !control.IsFocused;
        context.Draw(control.Label, ink);
        if (control.Keys is { } keys)
        {
            context.Draw(keys, isPlain ? ThemeColor.InkFaint : ink);
        }

        if (control.IsChecked == true)
        {
            DrawMark(control, context, ink);
        }

        if (control.Submenu is not null)
        {
            DrawArrow(control, context, isPlain ? ThemeColor.InkSoft : ink);
        }
    }

    /// <summary>Draws what is behind the row: nothing, or a color when the row is chosen or its menu is open.</summary>
    /// <param name="control">The item.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(MenuItem control, DrawContext context)
    {
        if (!control.IsEffectivelyEnabled)
        {
            return;
        }

        if (control.IsFocused)
        {
            context.Surface(context.Bounds, context.Theme.Sizes.ChoiceRadius, ThemeColor.Accent, Relief.Selection);
        }
        else if (control.IsSubmenuOpen)
        {
            // The keyboard can be in the menu of the item.
            context.Surface(context.Bounds, context.Theme.Sizes.ChoiceRadius, ThemeColor.Choice, Relief.Choice);
        }
    }

    /// <summary>Draws the mark of an item that is on.</summary>
    /// <param name="control">The item.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="color">The color of the row.</param>
    protected virtual void DrawMark(MenuItem control, DrawContext context, ThemeColor color)
        => DrawLines(context, control.IsRightToLeft, 8, [(3, .5), (6, 3.5), (11.5, -3.5)], color);

    /// <summary>Draws the arrow of an item that opens another menu.</summary>
    /// <param name="control">The item.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="color">The color of the arrow.</param>
    protected virtual void DrawArrow(MenuItem control, DrawContext context, ThemeColor color)
        => DrawLines(context, control.IsRightToLeft, context.Bounds.Width - 8 - MarkSize, [(5.5, -3.5), (9, 0), (5.5, 3.5)], color);

    /// <summary>Gets the color of the text.</summary>
    /// <param name="control">The item.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(MenuItem control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control switch
        {
            { IsEffectivelyEnabled: false } => ThemeColor.InkOff,
            { IsFocused: true } => ThemeColor.OnAccent,
            { IsDanger: true } => ThemeColor.FaultInk,
            _ => ThemeColor.Ink,
        };
    }

    /// <inheritdoc/>
    /// <remarks>The chosen row shows it.</remarks>
    protected override void DrawFocus(MenuItem control, DrawContext context)
    {
    }

    private static InsetsF64 GetPadding(MenuItem item) => new(item.Menu?.HasMarks == true ? 8 + MarkSize + Gap : 8, 0, 8, 0);

    /// <summary>Gets the width of what stands at the end of the row, with the space before it.</summary>
    private static double GetEnd(MenuItem item, MeasureContext context)
    {
        if (item.Submenu is not null)
        {
            return context.Round(Gap + MarkSize);
        }

        return item.Keys is { } keys ? context.Measure(keys, LayoutConstraints.Unbounded, TextKind.Caption).Natural.Width + context.Round(BeforeKeys + Gap) : 0;
    }

    private static void DrawLines(DrawContext context, bool isMirrored, double left, ReadOnlySpan<(double X, double Y)> points, ThemeColor color)
    {
        var (recorder, transform, stroke, bounds) = (context.Recorder, context.Transform, new Stroke(1.4) { Cap = LineCap.Round }, context.Bounds);
        for (var i = 1; i < points.Length; i++)
        {
            recorder.StrokeLine(Place(points[i - 1]), Place(points[i]), stroke, context.GetColor(color), transform);
        }

        PointF64 Place((double X, double Y) point)
        {
            var x = left + point.X;
            return new PointF64(isMirrored ? bounds.Width - x : x, (bounds.Height / 2) + point.Y);
        }
    }
}
