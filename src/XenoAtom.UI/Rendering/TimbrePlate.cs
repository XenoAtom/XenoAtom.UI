// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a plate: a face with a light on its upper edge.</summary>
public class TimbrePlate : ControlRenderer<Plate>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbrePlate Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Plate control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return context.Content(control, control.Padding, context.TextKind);
    }

    /// <inheritdoc/>
    public override void Arrange(Plate control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var place = context.Bounds.Deflate(context.Round(control.Padding));
        foreach (var child in control.Children)
        {
            context.Arrange(child, place);
        }
    }

    /// <inheritdoc/>
    public override void Render(Plate control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var radius = context.Theme.Sizes.PlateRadius;
        context.Fill(context.Bounds, radius, control.IsQuiet ? ThemeColor.PlateLow : ThemeColor.Plate);
        context.TopLight(context.Bounds, radius, ThemeColor.Edge);
        context.Outline(context.Bounds, radius, context.Theme.Outline, ThemeColor.LineStrong);
        context.Content(control, context.Ink);
    }
}
