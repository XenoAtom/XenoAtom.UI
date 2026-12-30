// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a spinner: three marks light up one after the other, and then there is a rest, all in one beat.</summary>
public class TimbreSpinner : ControlRenderer<Spinner>
{
    private const double Height = 9;
    private const double Mark = 3;
    private const double Pitch = 5;

    /// <summary>Gets the renderer.</summary>
    public static TimbreSpinner Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Spinner control, MeasureContext context)
    {
        var scale = GetScale(context.Sizes);
        return new SizeHints(context.RoundUp(new SizeF64(scale * ((2 * Pitch) + Mark + LeaningMarks.GetLean(Height)), scale * Height)));
    }

    /// <inheritdoc/>
    public override void Render(Spinner control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (!control.IsShown)
        {
            return;
        }

        for (var i = 0; i < 3; i++)
        {
            DrawMark(control, context, i, ThemeColor.Rest);
            using (context.Pulsing(Pulse.Step(Motion.Quarter, i * .25, (i + 1) * .25, low: 0)))
            {
                DrawMark(control, context, i, ThemeColor.Signal);
            }
        }
    }

    /// <summary>Draws one of the three marks.</summary>
    /// <param name="control">The spinner.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="mark">The mark, from 0 to 2.</param>
    /// <param name="color">The color.</param>
    protected virtual void DrawMark(Spinner control, DrawContext context, int mark, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(control);
        var scale = GetScale(context.Theme.Sizes);
        LeaningMarks.Fill(context, RectF64.FromSize(scale * mark * Pitch, (context.Bounds.Height - (scale * Height)) / 2, scale * Mark, scale * Height), control.IsRightToLeft, color);
    }

    /// <summary>Gets how much larger the marks are. They grow with the text beside them.</summary>
    /// <param name="sizes">The sizes of the theme.</param>
    /// <returns>The factor.</returns>
    protected static double GetScale(ThemeSizes sizes)
    {
        ArgumentNullException.ThrowIfNull(sizes);
        return Math.Max(1, sizes.TextScale);
    }
}
