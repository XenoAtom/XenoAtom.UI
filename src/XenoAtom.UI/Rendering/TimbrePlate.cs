// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a plate: a face with a light on its upper edge. The seam around the one with the keyboard is lit.</summary>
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
        DrawFace(control, context);
        context.Content(control, context.Ink);
    }

    /// <summary>Draws the plate without what is on it.</summary>
    /// <param name="control">The plate.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(Plate control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Surface(context.Bounds, context.Theme.Sizes.PlateRadius, control.IsQuiet ? ThemeColor.PlateLow : ThemeColor.Plate, control.IsLit ? Relief.Lit : Relief.Plate);
    }
}
