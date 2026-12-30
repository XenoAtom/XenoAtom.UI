// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The area for selecting of Timbre. It has no look but the ring for the keyboard: the texts in it show what is selected.</summary>
public class TimbreTextSelectionArea : ControlRenderer<TextSelectionArea>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreTextSelectionArea Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(TextSelectionArea control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return context.Content(control, default, context.TextKind);
    }

    /// <inheritdoc/>
    public override void Arrange(TextSelectionArea control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        foreach (var child in control.Children)
        {
            context.Arrange(child, context.Bounds);
        }
    }

    /// <inheritdoc/>
    public override void Render(TextSelectionArea control, DrawContext context) => context.Content(control, context.Ink);

    /// <inheritdoc/>
    protected override void DrawFocus(TextSelectionArea control, DrawContext context) => context.FocusRing(context.Bounds, 2);
}
