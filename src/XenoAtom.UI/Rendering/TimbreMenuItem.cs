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
    private const double Radius = 5;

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
        var label = context.Measure(control.Label, context.Constraints.Deflate(padding), TextKind.Body);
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
        var bounds = context.Bounds;
        var isEnabled = control.IsEffectivelyEnabled;
        var isChosen = isEnabled && control.IsFocused;
        if (isChosen || (isEnabled && control.IsSubmenuOpen))
        {
            // The keyboard can be in the menu of the item.
            context.Fill(bounds, Radius, isChosen ? ThemeColor.Accent : ThemeColor.Choice);
        }

        var ink = isChosen ? ThemeColor.OnAccent : isEnabled ? ThemeColor.Ink : ThemeColor.InkOff;
        context.Draw(control.Label, ink);
        if (control.Keys is { } keys)
        {
            context.Draw(keys, isChosen || !isEnabled ? ink : ThemeColor.InkFaint);
        }

        var middle = bounds.Height / 2;
        var isMirrored = control.IsRightToLeft;
        if (control.IsChecked == true)
        {
            Draw(context, (8, 0), [(3, .5), (6, 3.5), (11.5, -3.5)], ink);
        }

        if (control.Submenu is not null)
        {
            Draw(context, (bounds.Width - 8 - MarkSize, 0), [(5.5, -3.5), (9, 0), (5.5, 3.5)], isChosen || !isEnabled ? ink : ThemeColor.InkSoft);
        }

        void Draw(DrawContext context, (double X, double Y) origin, ReadOnlySpan<(double X, double Y)> points, ThemeColor color)
        {
            var (recorder, transform, stroke) = (context.Recorder, context.Transform, new Stroke(1.4) { Cap = LineCap.Round });
            for (var i = 1; i < points.Length; i++)
            {
                recorder.StrokeLine(Move(points[i - 1]), Move(points[i]), stroke, context.GetColor(color), transform);
            }

            PointF64 Move((double X, double Y) point)
            {
                var x = origin.X + point.X;
                return new PointF64(isMirrored ? bounds.Width - x : x, middle + origin.Y + point.Y);
            }
        }
    }

    /// <inheritdoc/>
    /// <remarks>The chosen row shows it.</remarks>
    public override void RenderFocus(MenuItem control, DrawContext context)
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
}
