// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the plate of something that floats. Its large shadow belongs to what lies above the window, see <see cref="Theme.FloatShadow"/>.</summary>
public class TimbreFloatPlate : ControlRenderer<FloatPlate>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreFloatPlate Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(FloatPlate control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return context.Content(control, control.Padding, context.TextKind);
    }

    /// <inheritdoc/>
    public override void Arrange(FloatPlate control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var place = context.Bounds.Deflate(context.Round(control.Padding));
        foreach (var child in control.Children)
        {
            context.Arrange(child, place, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
    }

    /// <inheritdoc/>
    public override void Render(FloatPlate control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        context.Content(control, ThemeColor.Ink);
    }

    /// <summary>Draws the plate without what is on it.</summary>
    /// <param name="control">The plate.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(FloatPlate control, DrawContext context)
    {
        var (bounds, sizes) = (context.Bounds, context.Theme.Sizes);
        var radius = control.IsSmall ? sizes.ControlRadius : sizes.PlateRadius;
        if (control.HasOwnShadow)
        {
            context.Shadow(bounds, radius, context.Theme.FloatShadow);
        }

        context.Surface(bounds, radius, ThemeColor.Float, Relief.Float);
    }
}
