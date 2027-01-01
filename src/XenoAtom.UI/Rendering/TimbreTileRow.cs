// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>
/// A tile of a list in the design system Timbre. A selected one has the soft accent and a line around it, which is also there when a picture covers the whole tile. While the list does not
/// have the keyboard, both are quiet.
/// </summary>
public class TimbreTileRow : ControlRenderer<TileRow>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreTileRow Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(TileRow control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return context.Content(control, control.Padding, TextKind.Body);
    }

    /// <inheritdoc/>
    public override void Arrange(TileRow control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Content is { } content)
        {
            context.Arrange(content, context.Bounds.Deflate(context.Round(control.Padding)), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        RowShape.ArrangeActions(context, control);
    }

    /// <inheritdoc/>
    public override void Render(TileRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        if (control.Content is { } content)
        {
            context.Draw(content, control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
        }

        if (control.IsSelected)
        {
            DrawMark(control, context);
        }

        if (control.ShowsCurrent)
        {
            DrawCurrent(control, context);
        }

        RowShape.DrawActions(context, control);
    }

    /// <summary>Draws what is behind the content.</summary>
    /// <param name="control">The tile.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(TileRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        RowShape.DrawFace(context, control);
    }

    /// <summary>Draws the mark of a selected tile over its content.</summary>
    /// <param name="control">The tile.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawMark(TileRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (radius, color) = (context.Theme.Sizes.ControlRadius, control.IsListFocused ? ThemeColor.Accent : ThemeColor.LineStrong);
        if (control.Padding == default)
        {
            // A picture can have the color of the mark, so a line in the color of the ground is between them.
            context.Outline(context.Bounds.Deflate(new InsetsF64(3)), Math.Max(0, radius - 3), 2, ThemeColor.Plate);
            context.Outline(context.Bounds, radius, 3, color);
        }
        else
        {
            context.Outline(context.Bounds, radius, 2, color);
        }
    }

    /// <summary>Draws a mark around the tile to which the keys have gone, see <see cref="ItemRow.ShowsCurrent"/>. It is inside of the mark of a selected one.</summary>
    /// <param name="control">The tile.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawCurrent(TileRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var radius = context.Theme.Sizes.ControlRadius;
        if (control.IsSelected)
        {
            var inside = control.Padding == default ? 5 : 3;
            context.Outline(context.Bounds.Deflate(new InsetsF64(inside)), Math.Max(0, radius - inside), 1, ThemeColor.Ink);
        }
        else
        {
            context.Outline(context.Bounds, radius, 1, ThemeColor.Accent);
        }
    }

    /// <inheritdoc/>
    /// <remarks>The list has the keyboard, and not the tile.</remarks>
    protected override void DrawFocus(TileRow control, DrawContext context)
    {
    }
}
