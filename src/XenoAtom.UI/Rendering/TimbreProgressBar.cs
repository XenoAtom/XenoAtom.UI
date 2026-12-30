// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws progress as a row of marks that lean as the logo does. The last mark that is on shines. When nobody knows how long it takes, a light runs over them.</summary>
public class TimbreProgressBar : ControlRenderer<ProgressBar>
{
    private const double Height = 8;
    private const double Mark = 3;
    private const double Pitch = 5;

    // The light goes on in so many steps, and a frame is only drawn for a step. A quarter of the marks are on.
    private const int Steps = 24;
    private const int LitSteps = 6;

    /// <summary>Gets the renderer.</summary>
    public static TimbreProgressBar Default { get; } = new();

    /// <summary>Gets how long a light takes from one end to the other: three beats.</summary>
    private static Motion Way => new(3 * Motion.Quarter.Duration);

    /// <inheritdoc/>
    public override SizeHints Measure(ProgressBar control, MeasureContext context)
        => new(context.RoundUp(new SizeF64(120, Height))) { Min = new SizeF64(4 * Pitch, Height), ShrinkX = 1 };

    /// <inheritdoc/>
    public override void Render(ProgressBar control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var count = GetCount(context.Bounds.Width);
        if (control.Done is { } done)
        {
            // Not empty when it has begun, and not full before it is done.
            var lit = done is 0 or 1 ? (int)done * count : Math.Clamp((int)Math.Round(done * count), Math.Min(1, count - 1), count - 1);
            DrawMarks(control, context, 0, lit, control.IsFailed ? ThemeColor.Fault : ThemeColor.Signal);
            DrawMarks(control, context, lit, count, ThemeColor.Rest);
            if (lit > 0 && !control.IsFailed)
            {
                DrawLight(control, context, lit - 1);
            }

            return;
        }

        DrawMarks(control, context, 0, count, ThemeColor.Rest);
        if (control.IsFailed)
        {
            DrawMarks(control, context, 0, count, ThemeColor.Fault);
        }
        else if (control.Window!.Application!.SystemSettings.HasReducedMotion == true)
        {
            // All marks would look as if it was done.
            DrawMarks(control, context, count * 2 / 5, count - (count * 2 / 5), ThemeColor.Signal);
        }
        else
        {
            const double Way = Steps + LitSteps;
            for (var step = 0; step < Steps; step++)
            {
                var (first, last) = (step * count / Steps, (step + 1) * count / Steps);
                if (first < last)
                {
                    using (context.Pulsing(Pulse.Step(TimbreProgressBar.Way, step / Way, (step + LitSteps) / Way, low: 0)))
                    {
                        DrawMarks(control, context, first, last, ThemeColor.Signal);
                    }
                }
            }
        }
    }

    /// <summary>Draws some of the marks.</summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="first">The first mark, from 0.</param>
    /// <param name="end">The one after the last mark.</param>
    /// <param name="color">The color.</param>
    protected virtual void DrawMarks(ProgressBar control, DrawContext context, int first, int end, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(control);
        for (var i = first; i < end; i++)
        {
            LeaningMarks.Fill(context, GetPlace(context, i), control.IsRightToLeft, color);
        }
    }

    /// <summary>Draws the light around the last mark that is on.</summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="mark">The mark, from 0.</param>
    protected virtual void DrawLight(ProgressBar control, DrawContext context, int mark)
    {
        ArgumentNullException.ThrowIfNull(control);
        var place = GetPlace(context, mark);
        var center = place.Center.X + (LeaningMarks.GetLean(Height) / 2);
        center = control.IsRightToLeft ? context.Bounds.Right - center : center;
        context.Shadow(RectF64.FromSize(center - 2, place.Top, 4, Height), 2, new Shadow { Color = context.GetColor(ThemeColor.GlowSignal), Blur = 10 });
    }

    /// <summary>Gets how many marks a bar has.</summary>
    /// <param name="width">The width of the bar.</param>
    /// <returns>The number of marks.</returns>
    protected static int GetCount(double width) => Math.Max(1, (int)((width - LeaningMarks.GetLean(Height) + Pitch - Mark) / Pitch));

    private static RectF64 GetPlace(DrawContext context, int mark) => RectF64.FromSize(mark * Pitch, (context.Bounds.Height - Height) / 2, Mark, Height);
}
