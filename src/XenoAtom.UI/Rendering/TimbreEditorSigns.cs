// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Rendering;

/// <summary>The signs before the lines of an editor in the design system Timbre: an icon for a problem or a bookmark, and a thin bar beside lines that have changed.</summary>
public class TimbreEditorSigns : ControlRenderer<EditorSigns>
{
    private const double BarWidth = 3;

    /// <summary>Gets the renderer.</summary>
    public static TimbreEditorSigns Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(EditorSigns control, MeasureContext context) => default;

    /// <inheritdoc/>
    public override void Render(EditorSigns control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        using var signs = new PooledBuffer<EditorLineSigns>(control.ShownLineCount);
        control.GetSigns(signs.Span);
        foreach (ref readonly var line in signs.Span)
        {
            if (line.Change is { } change)
            {
                DrawSign(context, change, line.Place, GetInk(control, change));
            }

            if (line.IsAfterRemoved)
            {
                DrawSign(context, EditorNoteKind.Removed, line.Place, GetInk(control, EditorNoteKind.Removed));
            }

            if (line.Sign is { } sign)
            {
                DrawSign(context, sign, line.Place, GetInk(control, sign));
            }
        }
    }

    private ThemeColor GetInk(EditorSigns control, EditorNoteKind kind) => control.IsEffectivelyEnabled ? GetColor(kind) : ThemeColor.InkOff;

    /// <summary>Draws a sign.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="kind">What it says.</param>
    /// <param name="line">The place of the line.</param>
    /// <param name="color">The color of <see cref="GetColor"/>, or the one of a control that is off.</param>
    protected virtual void DrawSign(DrawContext context, EditorNoteKind kind, EditorLinePlace line, ThemeColor color)
    {
        switch (kind)
        {
            case EditorNoteKind.Added:
                context.Fill(RectF64.FromSize(0, line.Top, BarWidth, line.Height), color);
                break;
            case EditorNoteKind.Changed:
                // The gaps say it to those who do not see the color.
                for (var y = 0.0; y < line.Height - 1; y += 4)
                {
                    context.Fill(RectF64.FromSize(0, line.Top + y, BarWidth, 2), color);
                }

                break;
            case EditorNoteKind.Removed:
                context.Fill(RectF64.FromSize(0, line.Top - 1, 3 * BarWidth, 2), color);
                break;
            default:
                var side = Math.Min(context.Theme.Sizes.SmallIcon, line.RowHeight - 2);
                var place = RectF64.FromSize(BarWidth, line.Top + ((line.RowHeight - side) / 2), context.Bounds.Width - BarWidth, side);
                context.Icon(GetIcon(kind), place, color);
                break;
        }
    }

    /// <summary>Gets the icon of a sign.</summary>
    /// <param name="kind">What it says.</param>
    protected virtual IconData GetIcon(EditorNoteKind kind) => EditorNoteLook.GetIcon(kind);

    /// <summary>Gets the color of a sign.</summary>
    /// <param name="kind">What it says.</param>
    protected virtual ThemeColor GetColor(EditorNoteKind kind) => EditorNoteLook.GetColor(kind);
}
