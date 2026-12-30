// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The link in a paragraph of Timbre: it has a line below, as a <see cref="TimbreLink"/> has, in each line of the text.</summary>
public class TimbreParagraphLink : ControlRenderer<ParagraphLink>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreParagraphLink Default { get; } = new();

    /// <inheritdoc/>
    /// <remarks>The paragraph gives it its place, which is the one of its letters.</remarks>
    public override SizeHints Measure(ParagraphLink control, MeasureContext context) => default;

    /// <inheritdoc/>
    public override void Render(ParagraphLink control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        using var places = control.GetPlaces(out var count);
        foreach (var place in places.Span[..count])
        {
            var top = place.Top + control.GetBaseline(place) + 2;
            DrawMark(control, context, new RectF64(place.Left, top, place.Right, top + 1));
        }
    }

    /// <summary>Draws the line below the letters in one line of the text.</summary>
    /// <param name="control">The link.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="line">The place of a thin line.</param>
    protected virtual void DrawMark(ParagraphLink control, DrawContext context, RectF64 line)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsEffectivelyEnabled)
        {
            context.Fill(control.IsHovered ? new RectF64(line.Left, line.Top, line.Right, line.Top + 2) : line, GetInk(control));
        }
    }

    /// <inheritdoc/>
    protected override void DrawFocus(ParagraphLink control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        using var places = control.GetPlaces(out var count);
        foreach (var place in places.Span[..count])
        {
            DrawFocus(control, context, place);
        }
    }

    /// <summary>Draws the ring of the link with the keyboard in one line of the text.</summary>
    /// <param name="control">The link.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the letters.</param>
    protected virtual void DrawFocus(ParagraphLink control, DrawContext context, RectF64 place) => context.FocusRing(place.Deflate(new InsetsF64(0, 1, 0, 1)), 2);

    /// <summary>Gets the color of the line.</summary>
    /// <param name="control">The link.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(ParagraphLink control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.IsPressed ? ThemeColor.Ink : ThemeColor.AccentInk;
    }
}
