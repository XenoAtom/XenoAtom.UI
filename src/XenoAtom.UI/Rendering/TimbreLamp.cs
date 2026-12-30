// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a lamp: a small square in the color of the state, and an empty one when it is off. Only the ember of a machine that works shines.</summary>
public class TimbreLamp : ControlRenderer<Lamp>
{
    private const double Gap = 8;

    /// <summary>Gets the renderer.</summary>
    public static TimbreLamp Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Lamp control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var size = context.RoundUp(new SizeF64(context.Sizes.Lamp, context.Sizes.Lamp));
        if (!HasText(control))
        {
            return new SizeHints(size);
        }

        var padding = new InsetsF64(size.Width + context.Round(Gap), 0, 0, 0);
        return context.Measure(control.Label, context.Constraints.Deflate(padding)).Inflate(padding).AtLeast(size);
    }

    /// <inheritdoc/>
    public override void Arrange(Lamp control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (HasText(control))
        {
            var bounds = context.Bounds;
            var left = context.Round(context.Sizes.Lamp) + context.Round(Gap);
            context.Arrange(control.Label, new RectF64(Math.Min(left, bounds.Right), 0, bounds.Right, bounds.Bottom), HorizontalAlignment.Start, VerticalAlignment.Center);
        }
        else
        {
            context.Arrange(control.Label, default);
        }
    }

    /// <inheritdoc/>
    public override void Render(Lamp control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (bounds, size) = (context.Bounds, context.Theme.Sizes.Lamp);
        DrawMark(control, context, RectF64.FromSize(control.IsRightToLeft ? bounds.Right - size : 0, (bounds.Height - size) / 2, size, size));
        if (HasText(control))
        {
            context.Draw(control.Label);
        }
    }

    /// <summary>Draws the light.</summary>
    /// <param name="control">The lamp.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The square of the light.</param>
    protected virtual void DrawMark(Lamp control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        const double Radius = 2;
        if (control.State == LampState.Off)
        {
            context.Outline(place, Radius, 1.5, ThemeColor.LineStrong);
        }
        else
        {
            context.Surface(place, Radius, GetColor(control.State), control.State == LampState.Busy ? Relief.Live : Relief.None);
        }
    }

    /// <summary>Gets the color of a light that is on.</summary>
    /// <param name="state">The state.</param>
    /// <returns>The color.</returns>
    protected static ThemeColor GetColor(LampState state) => state switch
    {
        LampState.Ok => ThemeColor.Ok,
        LampState.Busy => ThemeColor.Signal,
        LampState.Caution => ThemeColor.Caution,
        LampState.Fault => ThemeColor.Fault,
        _ => ThemeColor.LineStrong,
    };

    private static bool HasText(Lamp control) => !string.IsNullOrEmpty(control.Text);
}
