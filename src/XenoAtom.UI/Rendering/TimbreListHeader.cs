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
        return context.Content(control, new InsetsF64(GetStart(control, context.Sizes), s_padding.Top, s_padding.Right, s_padding.Bottom), TextKind.Overline).AtLeast(context.RoundUp(new SizeF64(0, context.Sizes.Row)));
    }

    /// <inheritdoc/>
    public override void Arrange(ListHeader control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control is { Content: { } content, Look: not ListHeaderKind.Line })
        {
            // Without a face it stands near its rows, and so apart from those of the group before.
            var isPlain = control.Look == ListHeaderKind.Plain;
            var place = context.Bounds.Deflate(context.Round(new InsetsF64(GetStart(control, context.Sizes), 0, s_padding.Right, isPlain ? s_padding.Bottom : 0)));
            context.Arrange(content, place, HorizontalAlignment.Stretch, isPlain ? VerticalAlignment.Bottom : VerticalAlignment.Center);
        }
    }

    /// <inheritdoc/>
    public override void Render(ListHeader control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        if (control.ShowsCurrent)
        {
            DrawCurrent(control, context);
        }

        if (control is { Content: { } content, Look: not ListHeaderKind.Line })
        {
            if (control.CanClose)
            {
                DrawArrow(control, context);
            }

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

        if (control is { CanClose: true, IsHovered: true })
        {
            context.Fill(context.Bounds, context.Theme.Sizes.ControlRadius, ThemeColor.Hover);
        }
    }

    /// <summary>Draws the arrow of a header that closes and opens its group.</summary>
    /// <param name="control">The header.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawArrow(ListHeader control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (sizes, bounds) = (context.Theme.Sizes, context.Bounds);
        var height = control.Content is { } content && control.Look == ListHeaderKind.Plain ? (2 * content.Position.Y) + content.Size.Height : bounds.Height;
        var place = TreeShape.Mirror(TreeShape.GetArrowPlace(RowShape.Side, height, sizes), bounds.Width, control.IsRightToLeft);
        context.Icon(control.IsClosed ? Icons.ChevronRight : Icons.ChevronDown, place, control.IsEffectivelyEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff);
    }

    /// <summary>Draws a mark around the header to which the keys have gone, see <see cref="ItemRow.ShowsCurrent"/>.</summary>
    /// <param name="control">The header.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawCurrent(ListHeader control, DrawContext context) => context.Outline(context.Bounds, context.Theme.Sizes.ControlRadius, 1, ThemeColor.Accent);

    /// <inheritdoc/>
    /// <remarks>The list has the keyboard, and not the header.</remarks>
    protected override void DrawFocus(ListHeader control, DrawContext context)
    {
    }

    private static double GetStart(ListHeader control, ThemeSizes sizes) => control.CanClose ? TreeShape.GetIconStart(RowShape.Side, sizes) : s_padding.Left;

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
