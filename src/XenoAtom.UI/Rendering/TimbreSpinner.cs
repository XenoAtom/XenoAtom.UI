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
        => new(context.RoundUp(new SizeF64((2 * Pitch) + Mark + LeaningMarks.GetLean(Height), Height)));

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
        LeaningMarks.Fill(context, RectF64.FromSize(mark * Pitch, (context.Bounds.Height - Height) / 2, Mark, Height), control.IsRightToLeft, color);
    }
}
