// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a scope as a screen: a well with a grid, a line that glows with a ground below it, and a light where the line comes in.</summary>
public class TimbreScope : ControlRenderer<Scope>
{
    private const double Line = 1.6;
    private const double Head = 6;

    // Of the color of the line, at its highest place.
    private const double GroundOpacity = .13;

    private static readonly InsetsF64 s_padding = new(0, 6, 14, 6);

    // The width of each line that makes the glow, from the outer to the inner one, and its part of the light.
    private static readonly (double Width, double Opacity)[] s_glow = [(14, .05), (11, .06), (8.5, .07), (6, .08), (3.5, .1)];

    /// <summary>Gets the renderer.</summary>
    public static TimbreScope Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Scope control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Measure(control.Message, context.Constraints);
        return new SizeHints(context.RoundUp(new SizeF64(360, 96))) { Min = new SizeF64(80, 40), ShrinkX = 1, ShrinkY = 1 };
    }

    /// <inheritdoc/>
    public override void Arrange(Scope control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Arrange(control.Message, context.Bounds, HorizontalAlignment.Center, VerticalAlignment.Center);
    }

    /// <inheritdoc/>
    public override void Render(Scope control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var plot = context.Bounds.Deflate(s_padding);
        DrawScreen(control, context, plot);
        using var shape = new ScopeShape(control, plot);
        var isLive = !control.IsPaused && control.IsEffectivelyEnabled;
        if (shape.HasCurve)
        {
            var tools = Keep(control, static () => new Tools());
            tools.Update(context.GetColor(isLive ? ThemeColor.Signal : ThemeColor.InkSoft), plot);
            using (context.Clipping(new RectF64(plot.Left, 0, plot.Right, context.Bounds.Bottom)))
            using (shape.Move(context))
            {
                var (first, last) = shape.GetTiles();
                for (var tile = first; tile <= last; tile++)
                {
                    context.BeginPicture();
                    DrawTile(context, shape, tile, tools, isLive ? context.GetColor(ThemeColor.GlowSignal) : default);
                }
            }

            using (context.Clipping(context.Bounds))
            using (shape.Lead(context))
            {
                DrawHead(control, context, RectF64.FromSize(-Head / 2, -Head / 2, Head, Head));
            }
        }

        using (context.Clipping(context.Bounds))
        using (shape.Tell(context))
        {
            context.Draw(control.Message, ThemeColor.InkFaint);
        }
    }

    /// <summary>Draws what is behind the curve.</summary>
    /// <param name="control">The scope.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="plot">Where the curve is seen.</param>
    protected virtual void DrawScreen(Scope control, DrawContext context, RectF64 plot)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Surface(context.Bounds, context.Theme.Sizes.ControlRadius, ThemeColor.Well, Relief.Well);
        ScopeShape.DrawGrid(control, context, plot, ThemeColor.Line);
    }

    /// <summary>Draws the light at the front of the curve.</summary>
    /// <param name="control">The scope.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the light, around the upper left corner of the scope. It is moved to the curve.</param>
    protected virtual void DrawHead(Scope control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        var isLive = !control.IsPaused && control.IsEffectivelyEnabled;
        context.Surface(place, place.Width / 2, isLive ? ThemeColor.SignalInk : ThemeColor.InkSoft, isLive ? Relief.Live : Relief.None);
    }

    private static void DrawTile(DrawContext context, in ScopeShape shape, int tile, Tools tools, Color glow)
    {
        var (path, transform, recorder) = (tools.Path, context.Transform, context.Recorder);
        using (recorder.Clip(shape.GetTile(tile), transform))
        {
            if (shape.TryCreateWide(tile, isGround: true, path))
            {
                recorder.Fill(path, tools.Ground!, transform);
            }

            if (glow.A > 0 && shape.TryCreateWide(tile, isGround: false, path))
            {
                foreach (var (width, opacity) in s_glow)
                {
                    recorder.Stroke(path, new Stroke(width) { Cap = LineCap.Round, Join = LineJoin.Round }, new Paint(glow).MultiplyOpacity(opacity), transform);
                }
            }
        }

        if (shape.TryCreateLine(tile, path))
        {
            recorder.Stroke(path, new Stroke(Line) { Cap = LineCap.Round, Join = LineJoin.Round }, tools.Color, transform);
        }
    }

    /// <summary>What is made once for a scope and its colors.</summary>
    private sealed class Tools
    {
        private RectF64 _plot;

        public PathBuilder Path { get; } = new();

        public Color Color { get; private set; }

        public LinearGradient? Ground { get; private set; }

        public void Update(Color color, RectF64 plot)
        {
            if (Ground is null || color != Color || plot.Top != _plot.Top || plot.Bottom != _plot.Bottom)
            {
                (Color, _plot) = (color, plot);
                Ground = new LinearGradient(new PointF64(0, plot.Top), new PointF64(0, plot.Bottom), color.WithAlpha(color.A * GroundOpacity), color.WithAlpha(0));
            }
        }
    }
}
