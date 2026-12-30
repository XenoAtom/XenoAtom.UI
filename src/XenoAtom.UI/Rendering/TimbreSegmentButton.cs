// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws what is on a segment, and a light below the pointer. <see cref="TimbreSegmentedControl"/> draws the key of the chosen one.</summary>
public class TimbreSegmentButton : ControlRenderer<SegmentButton>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreSegmentButton Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(SegmentButton control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return SegmentRow.Measure(control, context);
    }

    /// <inheritdoc/>
    public override void Arrange(SegmentButton control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        SegmentRow.Arrange(control, context);
    }

    /// <inheritdoc/>
    public override void Render(SegmentButton control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsEffectivelyEnabled && !control.IsChosen && (control.IsHovered || control.IsPressed))
        {
            context.Surface(context.Bounds, context.Theme.Sizes.ChoiceRadius, control.IsPressed ? ThemeColor.KeyDown : ThemeColor.Choice, Relief.Choice);
        }

        context.Content(control, GetInk(control));
    }

    /// <summary>Gets the color of the text or the icon.</summary>
    /// <param name="control">The segment.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(SegmentButton control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsChosen || control.IsHovered || control.IsPressed ? ThemeColor.Ink : ThemeColor.InkSoft;
    }
}
