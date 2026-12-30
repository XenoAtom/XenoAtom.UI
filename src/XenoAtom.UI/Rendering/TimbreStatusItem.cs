// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws one thing in a status bar. One with a command has a ground below the pointer.</summary>
public class TimbreStatusItem : ControlRenderer<StatusItem>
{
    // Half of the space between two items, so that the ground is a little larger than the text.
    private const double Side = 6;

    /// <summary>Gets the renderer.</summary>
    public static TimbreStatusItem Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(StatusItem control, MeasureContext context) => context.Content(control, new InsetsF64(Side, 2), TextKind.Caption);

    /// <inheritdoc/>
    public override void Arrange(StatusItem control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Arrange(control.ContentPart, context.Bounds.Deflate(context.Round(new InsetsF64(Side, 2))), HorizontalAlignment.Start, VerticalAlignment.Center);
    }

    /// <inheritdoc/>
    public override void Render(StatusItem control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        context.Draw(control.ContentPart, GetInk(control));
    }

    /// <summary>Draws what is behind the text: nothing while it rests.</summary>
    /// <param name="control">The item.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(StatusItem control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control is { Command: not null, IsEffectivelyEnabled: true } && (control.IsHovered || control.IsPressed))
        {
            context.Fill(context.Bounds, context.Theme.Sizes.CapRadius, control.IsPressed ? ThemeColor.Choice : ThemeColor.Hover);
        }
    }

    /// <summary>Gets the color of the text.</summary>
    /// <param name="control">The item.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(StatusItem control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control is { Command: not null, IsHovered: true } ? ThemeColor.Ink : ThemeColor.InkSoft;
    }
}
