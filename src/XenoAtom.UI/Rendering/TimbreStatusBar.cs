// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the lowest line of a window as a low plate, in the voice of the machine.</summary>
public class TimbreStatusBar : ControlRenderer<StatusBar>
{
    // With the space of an item itself, a text begins 12 units from the edge.
    private const double Side = 6;

    // Between two of the three parts.
    private const double Gap = 4;

    /// <summary>Gets the renderer.</summary>
    public static TimbreStatusBar Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(StatusBar control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (start, end) = (Measure(control.StartPart, context), Measure(control.EndPart, context));
        var keys = control.KeysPart is { } part ? Measure(part, context) : default;
        var (side, gap) = (2 * context.Round(Side), context.Round(Gap));
        var width = side + start.Width + (end.Width > 0 ? gap + end.Width : 0) + (keys.Width > 0 ? gap + keys.Width : 0);
        var height = Math.Max(context.Sizes.GetText(TextKind.Caption).LineHeight + 10, Math.Max(start.Height, Math.Max(keys.Height, end.Height)) + 2);
        var size = context.RoundUp(new SizeF64(width, height));
        return new SizeHints { Min = new SizeF64(side, size.Height), Natural = size, GrowX = 1, ShrinkX = 1 };

        static SizeF64 Measure(Visual part, MeasureContext context)
            => context.Measure(part, new LayoutConstraints(double.PositiveInfinity, double.PositiveInfinity), TextKind.Caption).Natural;
    }

    /// <inheritdoc/>
    public override void Arrange(StatusBar control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var gap = context.Round(Gap);
        var room = context.Bounds.Deflate(context.Round(new InsetsF64(Side, 0)));

        // Each part has what the more important ones leave, and drops itself what has no room.
        var start = Math.Min(room.Width, GetWidth(control.StartPart, context));
        var end = Math.Min(Math.Max(0, room.Width - start - (start > 0 ? gap : 0)), GetWidth(control.EndPart, context));
        context.Arrange(control.StartPart, RectF64.FromSize(room.Left, room.Top, start, room.Height), HorizontalAlignment.Stretch, VerticalAlignment.Center);

        // What is left out makes the part at the end shorter, and it still ends at the edge.
        context.Arrange(control.EndPart, RectF64.FromSize(room.Right - end, room.Top, end, room.Height), HorizontalAlignment.Stretch, VerticalAlignment.Center);
        if (control.KeysPart is { } keys)
        {
            var left = room.Left + start + (start > 0 ? gap : 0);
            context.Arrange(keys, RectF64.FromSize(left, room.Top, Math.Max(0, room.Right - end - (end > 0 ? gap : 0) - left), room.Height), HorizontalAlignment.Stretch, VerticalAlignment.Center);
        }

        static double GetWidth(Visual part, ArrangeContext context) => context.Measure(part, new LayoutConstraints(double.PositiveInfinity, double.PositiveInfinity)).Natural.Width;
    }

    /// <inheritdoc/>
    public override void Render(StatusBar control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        context.Draw(control.StartPart, ThemeColor.InkSoft);
        if (control.KeysPart is { } keys)
        {
            context.Draw(keys, ThemeColor.InkSoft);
        }

        context.Draw(control.EndPart, ThemeColor.InkSoft);
    }

    /// <summary>Draws the bar without its items.</summary>
    /// <param name="control">The bar.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(StatusBar control, DrawContext context)
        => context.Surface(context.Bounds, context.Theme.Sizes.PlateRadius, ThemeColor.PlateLow, Relief.Plate);
}
