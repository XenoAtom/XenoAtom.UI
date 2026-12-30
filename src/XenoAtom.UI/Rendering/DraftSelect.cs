// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a closed <see cref="Select"/> as a frame of one line.</summary>
public class DraftSelect : ControlRenderer<Select>
{
    /// <summary>Gets the renderer.</summary>
    public static DraftSelect Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Select control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return SelectShape.Measure(control, context, TextKind.Numeric);
    }

    /// <inheritdoc/>
    public override void Arrange(Select control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        SelectShape.Arrange(control, context);
    }

    /// <inheritdoc/>
    public override void Render(Select control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        SelectShape.DrawContent(control, context);
    }

    /// <summary>Draws the frame, without what is in it.</summary>
    /// <param name="control">The control.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(Select control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (isEnabled, isDown) = (control.IsEffectivelyEnabled, control.IsPressed || control.IsOpen);
        if (isEnabled && (isDown || control.IsHovered))
        {
            context.Fill(context.Bounds, isDown ? ThemeColor.KeyDown : ThemeColor.Choice);
        }

        context.Outline(context.Bounds, 0, 1, isEnabled ? ThemeColor.LineStrong : ThemeColor.Line);
    }

    /// <inheritdoc/>
    protected override void DrawFocus(Select control, DrawContext context) => context.Outline(context.Bounds.Inflate(3), 0, 1, ThemeColor.Accent);
}
