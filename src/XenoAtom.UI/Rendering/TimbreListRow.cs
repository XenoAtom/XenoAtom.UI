// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>
/// A row of a list in the design system Timbre. A selected one has the soft accent while the list has the keyboard, and a quiet color otherwise. The row to which the keys have gone has a
/// ring when it is not the selected one.
/// </summary>
public class TimbreListRow : ControlRenderer<ListRow>
{
    // Above and below something with several lines. A single line has as much in the height of a row.
    private static readonly InsetsF64 s_padding = new(RowShape.Side, 3);

    /// <summary>Gets the renderer.</summary>
    public static TimbreListRow Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(ListRow control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return context.Content(control, s_padding, TextKind.Body).AtLeast(context.RoundUp(new SizeF64(0, context.Sizes.Row)));
    }

    /// <inheritdoc/>
    public override void Arrange(ListRow control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Content is { } content)
        {
            context.Arrange(content, context.Bounds.Deflate(new InsetsF64(s_padding.Left, 0)), HorizontalAlignment.Stretch, VerticalAlignment.Center);
        }

        RowShape.ArrangeActions(context, control);
    }

    /// <inheritdoc/>
    public override void Render(ListRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        if (control.Content is { } content)
        {
            context.Draw(content, control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
        }

        if (control.ShowsCurrent)
        {
            DrawCurrent(control, context);
        }

        RowShape.DrawActions(context, control);
    }

    /// <summary>Draws what is behind the row.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(ListRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        RowShape.DrawFace(context, control);
    }

    /// <summary>Draws a mark around the row to which the keys have gone, see <see cref="ItemRow.ShowsCurrent"/>.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawCurrent(ListRow control, DrawContext context)
    {
        context.Outline(context.Bounds, context.Theme.Sizes.ControlRadius, 1, ThemeColor.Accent);
    }

    /// <inheritdoc/>
    /// <remarks>The list has the keyboard, and not the row.</remarks>
    protected override void DrawFocus(ListRow control, DrawContext context)
    {
    }
}
