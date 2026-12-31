// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a small curve as a line with round corners: gray while it is quiet, and in the color of a signal while it is live.</summary>
public class TimbreSparkline : ControlRenderer<Sparkline>
{
    private const double Line = 1.3;

    /// <summary>Gets the renderer.</summary>
    public static TimbreSparkline Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Sparkline control, MeasureContext context) => SparklineShape.Measure(context);

    /// <inheritdoc/>
    public override void Render(Sparkline control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var path = Keep(control, static () => new PathBuilder());

        // The line is within the bounds, also at the smallest and at the largest value.
        if (SparklineShape.TryCreate(control, context.Bounds.Deflate(Line / 2), 1 / control.SystemWindow!.Scale, path))
        {
            context.Recorder.Stroke(path, new Stroke(Line) { Cap = LineCap.Round, Join = LineJoin.Round }, context.GetColor(GetColor(control)), context.Transform);
        }
    }

    /// <summary>Gets the color of the curve.</summary>
    /// <param name="control">The sparkline.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetColor(Sparkline control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsLive ? ThemeColor.Signal : control.IsInSelectedRow ? ThemeColor.AccentInk : ThemeColor.InkFaint;
    }
}
