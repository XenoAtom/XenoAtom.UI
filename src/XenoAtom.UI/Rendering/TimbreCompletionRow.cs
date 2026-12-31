// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a row in the list of an editor with what can stand at the caret. The one that Enter takes has the color of the accent, as in a menu.</summary>
public class TimbreCompletionRow : ControlRenderer<CompletionRow>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreCompletionRow Default { get; } = new();

    /// <summary>Gets the space around the content.</summary>
    protected virtual InsetsF64 Padding => new(8, 3);

    /// <inheritdoc/>
    public override SizeHints Measure(CompletionRow control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var padding = context.Round(Padding);
        return (context.Measure(control.Body, context.Constraints.Deflate(padding)).Inflate(padding) with { ShrinkY = 0 }).AtLeast(context.RoundUp(new SizeF64(0, context.Sizes.MenuRow)));
    }

    /// <inheritdoc/>
    public override void Arrange(CompletionRow control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Arrange(control.Body, context.Bounds.Deflate(context.Round(Padding)), HorizontalAlignment.Stretch, VerticalAlignment.Center);
    }

    /// <inheritdoc/>
    public override void Render(CompletionRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        context.Draw(control.Body, control.IsCurrent ? ThemeColor.OnAccent : ThemeColor.Ink);
    }

    /// <summary>Draws what is behind the row: the accent for the one that Enter takes, and a quiet color below the pointer.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(CompletionRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsCurrent)
        {
            RowShape.DrawCurrent(context);
        }
        else if (control.IsHovered)
        {
            context.Fill(context.Bounds, context.Theme.Sizes.ChoiceRadius, ThemeColor.Hover);
        }
    }
}
