// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the header of a group in a list: a quiet surface that hides the rows that go on below it, and a line under it.</summary>
public class TimbreListHeader : ControlRenderer<ListHeader>
{
    // With a line in the middle of it.
    private const double LineRoom = 9;

    private static readonly InsetsF64 s_padding = new(RowShape.Side, 3);

    /// <summary>Gets the renderer.</summary>
    public static TimbreListHeader Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(ListHeader control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Look == ListHeaderKind.Line)
        {
            return new SizeHints(context.RoundUp(new SizeF64(0, control.Index == 0 ? 0 : LineRoom))) { GrowX = 1 };
        }

        // As high as a row, also without a face: the list expects this height of the rows that it has not measured yet.
        return context.Content(control, s_padding, TextKind.Overline).AtLeast(context.RoundUp(new SizeF64(0, context.Sizes.Row)));
    }

    /// <inheritdoc/>
    public override void Arrange(ListHeader control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control is { Content: { } content, Look: not ListHeaderKind.Line })
        {
            // Without a face it stands near its rows, and so apart from those of the group before.
            var isPlain = control.Look == ListHeaderKind.Plain;
            var place = context.Bounds.Deflate(context.Round(new InsetsF64(s_padding.Left, 0, s_padding.Right, isPlain ? s_padding.Bottom : 0)));
            context.Arrange(content, place, HorizontalAlignment.Stretch, isPlain ? VerticalAlignment.Bottom : VerticalAlignment.Center);
        }
    }

    /// <inheritdoc/>
    public override void Render(ListHeader control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        if (control is { Content: { } content, Look: not ListHeaderKind.Line })
        {
            context.Draw(content, !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.Look == ListHeaderKind.Band ? ThemeColor.InkSoft : ThemeColor.InkFaint);
        }
    }

    /// <summary>Draws what is behind the header. Nothing may show through it when it stays at the top.</summary>
    /// <param name="control">The header.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(ListHeader control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        switch (control.Look)
        {
            case ListHeaderKind.Band:
                context.Fill(context.Bounds, context.Theme.Sizes.ControlRadius, ThemeColor.PlateLow);
                break;
            case ListHeaderKind.Float:
                context.Fill(context.Bounds, ThemeColor.Float);
                break;
            case ListHeaderKind.Line:
                DrawLine(control, context, ThemeColor.Line);
                break;
        }
    }

    /// <summary>Draws a line in the middle, but not above the first group.</summary>
    private protected static void DrawLine(ListHeader control, DrawContext context, ThemeColor color)
    {
        if (control.Index > 0)
        {
            var (bounds, thickness) = (context.Bounds, 1);
            context.Fill(RectF64.FromSize(RowShape.Side, Math.Floor((bounds.Height - thickness) / 2), Math.Max(0, bounds.Width - (2 * RowShape.Side)), thickness), color);
        }
    }
}
