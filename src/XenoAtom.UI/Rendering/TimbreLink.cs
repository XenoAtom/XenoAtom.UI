// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a link as a text in azure with a line below. The line is stronger under the pointer.</summary>
public class TimbreLink : ControlRenderer<Link>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreLink Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Link control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return context.Measure(control.Label, context.Constraints);
    }

    /// <inheritdoc/>
    public override void Arrange(Link control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Arrange(control.Label, context.Bounds, HorizontalAlignment.Start, VerticalAlignment.Center);
    }

    /// <inheritdoc/>
    public override void Render(Link control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var label = control.Label;
        var top = label.Position.Y + control.LabelBaseline + 2;
        context.Draw(label, GetInk(control));
        DrawMark(control, context, new RectF64(label.Position.X, top, label.Position.X + label.Size.Width, top + 1));
    }

    /// <summary>Draws the line below the text.</summary>
    /// <param name="control">The link.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="line">The place of a thin line.</param>
    protected virtual void DrawMark(Link control, DrawContext context, RectF64 line)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsEffectivelyEnabled)
        {
            context.Fill(control.IsHovered ? new RectF64(line.Left, line.Top, line.Right, line.Top + 2) : line, GetInk(control));
        }
    }

    /// <inheritdoc/>
    protected override void DrawFocus(Link control, DrawContext context) => context.FocusRing(context.Bounds, 2);

    /// <summary>Gets the color of the text and of the line.</summary>
    /// <param name="control">The link.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(Link control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsPressed ? ThemeColor.Ink : ThemeColor.AccentInk;
    }
}
