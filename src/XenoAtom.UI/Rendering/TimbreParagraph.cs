// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The paragraph of Timbre: names in code stand on small plates.</summary>
public class TimbreParagraph : ControlRenderer<Paragraph>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreParagraph Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Paragraph control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.MeasureText(context);
    }

    /// <inheritdoc/>
    public override void Arrange(Paragraph control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.ArrangeText(context);
    }

    /// <inheritdoc/>
    public override void Render(Paragraph control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        for (var i = 0; i < control.CodeCount; i++)
        {
            using var areas = control.GetCodeAreas(i, out var count);
            foreach (var area in areas.Span[..count])
            {
                DrawCode(control, context, area);
            }
        }

        var isOff = !control.IsEffectivelyEnabled;
        control.DrawText(context, isOff ? ThemeColor.InkOff : control.Color, isOff);
        context.Content(control, context.Ink);
    }

    /// <summary>Draws what is behind a name in code.</summary>
    /// <param name="control">The paragraph.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the letters in one line.</param>
    protected virtual void DrawCode(Paragraph control, DrawContext context, RectF64 place)
        => context.Fill(new RectF64(place.Left - 2, place.Top + 1, place.Right + 2, place.Bottom - 1), context.Theme.Sizes.CapRadius, ThemeColor.Well);

    /// <inheritdoc/>
    protected override void DrawFocus(Paragraph control, DrawContext context) => context.FocusRing(context.Bounds, 2);
}
