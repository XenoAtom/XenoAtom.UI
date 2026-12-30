// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a scope as a thin line in a frame.</summary>
public class DraftScope : ControlRenderer<Scope>
{
    private static readonly InsetsF64 s_padding = new(1, 6, 8, 6);

    /// <summary>Gets the renderer.</summary>
    public static DraftScope Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Scope control, MeasureContext context) => TimbreScope.Default.Measure(control, context);

    /// <inheritdoc/>
    public override void Arrange(Scope control, ArrangeContext context) => TimbreScope.Default.Arrange(control, context);

    /// <inheritdoc/>
    public override void Render(Scope control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var plot = context.Bounds.Deflate(s_padding);
        ScopeShape.DrawGrid(control, context, plot, ThemeColor.Line);
        context.Outline(context.Bounds, 0, 1, ThemeColor.LineStrong);
        using var shape = new ScopeShape(control, plot);
        if (shape.HasCurve)
        {
            var color = context.GetColor(!control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsPaused ? ThemeColor.InkSoft : ThemeColor.Signal);
            var path = Keep(control, static () => new PathBuilder());
            using (context.Clipping(new RectF64(plot.Left, 0, plot.Right, context.Bounds.Bottom)))
            using (shape.Move(context))
            {
                var (first, last) = shape.GetTiles();
                for (var tile = first; tile <= last; tile++)
                {
                    context.BeginPicture();
                    if (shape.TryCreateLine(tile, path))
                    {
                        context.Recorder.Stroke(path, new Stroke(1) { Cap = LineCap.Round, Join = LineJoin.Round }, color, context.Transform);
                    }
                }
            }

            using (context.Clipping(context.Bounds))
            using (shape.Lead(context))
            {
                context.Recorder.FillRect(RectF64.FromSize(0, -.5, context.Bounds.Right - plot.Right - 1, 1), color, context.Transform);
            }
        }

        using (context.Clipping(context.Bounds))
        using (shape.Tell(context))
        {
            context.Draw(control.Message, ThemeColor.InkSoft);
        }
    }
}
