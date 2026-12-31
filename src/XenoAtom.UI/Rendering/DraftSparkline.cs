// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a small curve as a thin line over a base line.</summary>
public class DraftSparkline : ControlRenderer<Sparkline>
{
    /// <summary>Gets the renderer.</summary>
    public static DraftSparkline Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Sparkline control, MeasureContext context) => SparklineShape.Measure(context);

    /// <inheritdoc/>
    public override void Render(Sparkline control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        context.Fill(new RectF64(0, Math.Max(0, bounds.Bottom - 1), bounds.Right, bounds.Bottom), ThemeColor.Line);
        var path = Keep(control, static () => new PathBuilder());
        if (SparklineShape.TryCreate(control, new RectF64(.5, .5, bounds.Right - .5, bounds.Bottom - 1.5), 1 / control.SystemWindow!.Scale, path))
        {
            var color = !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsLive ? ThemeColor.Signal : ThemeColor.InkSoft;
            context.Recorder.Stroke(path, new Stroke(1), context.GetColor(color), context.Transform);
        }
    }
}
