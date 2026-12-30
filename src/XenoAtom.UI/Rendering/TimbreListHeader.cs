// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the header of a group in a list: a quiet surface that hides the rows that go on below it, and a line under it.</summary>
public class TimbreListHeader : ControlRenderer<ListHeader>
{
    private static readonly InsetsF64 s_padding = new(RowShape.Side, 3);

    /// <summary>Gets the renderer.</summary>
    public static TimbreListHeader Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(ListHeader control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return context.Content(control, s_padding, TextKind.Overline).AtLeast(context.RoundUp(new SizeF64(0, context.Sizes.Row)));
    }

    /// <inheritdoc/>
    public override void Arrange(ListHeader control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Content is { } content)
        {
            context.Arrange(content, context.Bounds.Deflate(new InsetsF64(s_padding.Left, 0)), HorizontalAlignment.Stretch, VerticalAlignment.Center);
        }
    }

    /// <inheritdoc/>
    public override void Render(ListHeader control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        if (control.Content is { } content)
        {
            context.Draw(content, !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsOnFloat ? ThemeColor.InkFaint : ThemeColor.InkSoft);
        }
    }

    /// <summary>Draws what is behind the header. Nothing may show through it.</summary>
    /// <param name="control">The header.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(ListHeader control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Fill(context.Bounds, control.IsOnFloat ? 0 : context.Theme.Sizes.ControlRadius, control.IsOnFloat ? ThemeColor.Float : ThemeColor.PlateLow);
    }
}
