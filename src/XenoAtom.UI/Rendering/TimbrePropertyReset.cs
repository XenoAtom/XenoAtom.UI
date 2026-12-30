// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the dot of a property that is not the default. Below the pointer it becomes the sign for what a press does.</summary>
public class TimbrePropertyReset : ControlRenderer<PropertyReset>
{
    private const double Side = 5;

    /// <summary>Gets the renderer that all dots share.</summary>
    public static TimbrePropertyReset Default { get; } = new();

    /// <inheritdoc/>
    /// <remarks>It is larger than what is seen, because a pointer has to hit it.</remarks>
    public override SizeHints Measure(PropertyReset control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return new SizeHints(context.RoundUp(new SizeF64(context.Sizes.SmallIcon, context.Sizes.SmallIcon)));
    }

    /// <inheritdoc/>
    public override void Render(PropertyReset control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var color = control.IsEffectivelyEnabled ? ThemeColor.AccentInk : ThemeColor.InkOff;
        var (bounds, icon) = (context.Bounds, CollapsibleShape.GetArrowSize(context.Theme.Sizes));

        // Below the arrow of the group.
        var middle = control.IsRightToLeft ? bounds.Right - (icon / 2) : icon / 2;
        if (control.IsHovered || control.IsPressed)
        {
            context.Icon(Icons.Undo, RectF64.FromSize(middle - (icon / 2), (bounds.Height - icon) / 2, icon, icon), color);
        }
        else
        {
            DrawDot(context, RectF64.FromSize(middle - (Side / 2), (bounds.Height - Side) / 2, Side, Side), color);
        }
    }

    /// <summary>Draws the dot.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">Its place.</param>
    /// <param name="color">Its color.</param>
    protected virtual void DrawDot(DrawContext context, RectF64 place, ThemeColor color) => context.Fill(place, 1, color);
}
