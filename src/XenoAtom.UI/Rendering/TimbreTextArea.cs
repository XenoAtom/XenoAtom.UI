// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>A field for a text of several lines in the design system Timbre: the well of a <see cref="TimbreTextField"/>, as high as its text.</summary>
public class TimbreTextArea : ControlRenderer<TextArea>
{
    // Around the text, as at the sides of a field in one line.
    private const double Side = 8;
    private const double Top = 6;
    private const double Gap = 7;

    // Around a bar for a search, which stands above the text.
    private static readonly InsetsF64 s_cornerSpace = new(Side, Top, Side, Top);

    // A usual line of a note. A form gives a field the width that it wants.
    private const double UsualWidth = 320;

    // In a cell: below the last line, and for the caret behind the longest one.
    private const double CellBottom = 3;
    private const double CaretRoom = 3;

    /// <summary>Gets the renderer that all of them share.</summary>
    public static TimbreTextArea Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(TextArea control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsInCell)
        {
            // The text begins where the one of the cell does, and stays there when it gets more lines.
            var row = context.Sizes.GetText(TextKind.Body).LineHeight;
            var top = Math.Max(0, (control.CellHeight - row) / 2);
            var side = CellTile.Side;
            var content = control.MeasureContent(context, new InsetsF64(side, top, side, Math.Min(top, CellBottom)));
            var width = Math.Min(control.MeasureLines(context) + (2 * side) + CaretRoom, context.Constraints.MaxWidth);
            return content with { Natural = new SizeF64(width, content.Natural.Height) };
        }

        // The sign of an error has its room at all times: the text would wrap at other places while somebody writes.
        var sign = context.Sizes.SmallIcon + Gap;
        var end = control.Error is null ? Side + sign : Side;
        var hints = control.MeasureContent(context, control.IsRightToLeft ? new InsetsF64(end, Top, Side, Top) : new InsetsF64(Side, Top, end, Top));
        return hints with { Natural = new SizeF64(UsualWidth, hints.Natural.Height) };
    }

    /// <inheritdoc/>
    public override void Arrange(TextArea control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        if (control.IsInCell)
        {
            control.ArrangeContent(context, bounds, default);
            return;
        }

        var right = control.Error is null ? bounds.Right : Math.Max(bounds.Left, bounds.Right - context.Round(context.Sizes.SmallIcon + Gap));
        control.ArrangeContent(context, new RectF64(bounds.Left, bounds.Top, right, bounds.Bottom), s_cornerSpace);
    }

    /// <inheritdoc/>
    public override void Render(TextArea control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (isEnabled, hasError) = (control.IsEffectivelyEnabled, control.Error is not null);
        if (control.IsInCell)
        {
            DrawInCell(control, context, hasError);
            return;
        }

        DrawFace(control, context);
        context.Content(control, isEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
        if (isEnabled && (hasError || control.IsFocused))
        {
            // Also after a click: who writes looks for the place of the letters.
            DrawRing(control, context, hasError ? ThemeColor.Fault : ThemeColor.Accent);
        }

        if (hasError)
        {
            DrawError(control, context);
        }
    }

    /// <summary>Draws the well without what is in it.</summary>
    /// <param name="control">The field.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(TextArea control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (bounds, radius) = (context.Bounds, context.Theme.Sizes.ControlRadius);
        if (control.IsEffectivelyEnabled)
        {
            context.Surface(bounds, radius, ThemeColor.Well, Relief.Well);
        }
        else
        {
            context.Outline(bounds, radius, 1, ThemeColor.Line);
        }
    }

    /// <summary>Draws the field in a cell of a <see cref="CellGrid"/>. It hides the cells over which it grows.</summary>
    /// <param name="control">The field.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="hasError">Whether its text is wrong.</param>
    protected virtual void DrawInCell(TextArea control, DrawContext context, bool hasError)
    {
        ArgumentNullException.ThrowIfNull(control);

        // The frame is on the lines around the cells, as the one of the active cell.
        var bounds = context.Bounds;
        var frame = new RectF64(bounds.Left - 1, bounds.Top - 1, bounds.Right, bounds.Bottom);
        context.Fill(frame, ThemeColor.Plate);
        context.Content(control, ThemeColor.Ink);
        context.Outline(frame, 0, 2, hasError ? ThemeColor.Fault : ThemeColor.Accent);
    }

    /// <summary>Draws the ring around a field that has the keyboard, or whose text is wrong.</summary>
    /// <param name="control">The field.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="color">The color, which tells one from the other.</param>
    protected virtual void DrawRing(TextArea control, DrawContext context, ThemeColor color)
    {
        context.Outline(context.Bounds.Inflate(2), context.Theme.Sizes.ControlRadius + 2, 2, color);
    }

    /// <summary>Draws the sign at the end of the first line of a text that is wrong. A color alone does not tell it to everybody.</summary>
    /// <param name="control">The field.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawError(TextArea control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (sizes, side) = (context.Theme.Sizes, context.Theme.Sizes.SmallIcon);
        var left = control.IsRightToLeft ? Side : context.Bounds.Width - Side - side;
        var top = Top + ((sizes.GetText(TextKind.Body).LineHeight - side) / 2);
        context.Icon(Icons.Warning, RectF64.FromSize(left, top, side, side), control.IsEffectivelyEnabled ? ThemeColor.FaultInk : ThemeColor.InkOff);
    }

    /// <inheritdoc/>
    /// <remarks>The ring is there with each focus, see <see cref="Render"/>.</remarks>
    protected override void DrawFocus(TextArea control, DrawContext context)
    {
    }
}
