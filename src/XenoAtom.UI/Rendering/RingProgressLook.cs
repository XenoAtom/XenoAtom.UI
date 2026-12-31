// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>
/// Draws progress as a ring. A large one has the number in its middle, and a sign when the work waits, has failed or is done. A small one stands beside a text or on a button. For a value
/// with limits and a scale, use a <see cref="Gauge"/>.
/// </summary>
public class RingProgressLook : ProgressBarLook
{
    private const double Large = 40;
    private const double Middle = 22;
    private const double Top = -Math.PI / 2;

    /// <summary>Initializes a new instance of the <see cref="RingProgressLook"/> class.</summary>
    public RingProgressLook() => Height = 48;

    /// <summary>Gets how thick the ring is. By default <see cref="double.NaN"/>: it goes with the size.</summary>
    public double Thickness { get; init; } = double.NaN;

    /// <inheritdoc/>
    public override SizeHints Measure(ProgressBar control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var side = !double.IsNaN(control.Height) ? control.Height : !double.IsNaN(control.Width) ? control.Width : Height;
        return new SizeHints(context.RoundUp(new SizeF64(side, side)));
    }

    /// <inheritdoc/>
    public override void Render(ProgressBar control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var diameter = Math.Min(context.Bounds.Width, context.Bounds.Height);
        if (!(diameter > 0))
        {
            return;
        }

        var radius = diameter / 2;
        var line = Math.Min(radius, double.IsNaN(Thickness) ? Math.Clamp(diameter * .11, 2, 14) : Thickness);
        var place = new ArcPlace(context.Bounds.Center, radius, line, Top, Math.Tau);
        var (color, kept) = (GetColor(control, context), Keep(control, static () => new Kept()));
        place.Stroke(context, kept.Path, radius, line, Top, Math.Tau, context.GetColor(GetRestColor(context)));
        if (control.SecondDone is { } second)
        {
            using (context.Sweeping(ProgressShape.Second, place.Center, radius + 1, Top, place.GetAngle(second), ProgressShape.GetLongest(second)))
            {
                place.Stroke(context, kept.Path, radius, line, Top, Math.Tau, context.GetColor(color).WithAlpha(ProgressShape.SecondStrength));
            }
        }

        if (control.Done is { } done)
        {
            DrawArc(control, context, place, kept.Path, done, color);
        }
        else
        {
            // What is done begins at the top when somebody knows it.
            context.Sweeping(ProgressShape.Piece, place.Center, radius + 1, Top, place.GetAngle(0), ProgressShape.GetLongest(0)).Dispose();
            context.Turning(ProgressShape.Light, place.Center, radius, place.GetAngle(0), ProgressShape.GetLongest(0)).Dispose();
            DrawUnknown(control, context, place, kept, color);
        }

        DrawMiddle(control, context, place, color);
    }

    private static void DrawUnknown(ProgressBar control, DrawContext context, in ArcPlace place, Kept kept, ThemeColor color)
    {
        var (radius, line, diameter) = (place.Radius, place.Thickness, 2 * place.Radius);
        if (control.IsFailed)
        {
            place.Stroke(context, kept.Path, radius, line, Top, Math.Tau, context.GetColor(color));
        }
        else if (IsAtWork(control) && !control.SystemWindow!.Application!.TracksReducedMotion)
        {
            context.Loop(kept.GetRun(line / diameter), RectF64.FromSize(place.Center.X - radius, place.Center.Y - radius, diameter, diameter), color, ProgressShape.GetSpeed(control), start: default, rest: double.NaN);
        }
        else
        {
            place.Stroke(context, kept.Path, radius, line, Top, Math.Tau / 4, context.GetColor(color));
        }
    }

    private ThemeColor GetColor(ProgressBar control, DrawContext context) => IsOnColor(context) && control.Color.IsInherited ? context.Ink : GetColor(control);

    // On the main button of a dialog the ring has the color of the text.
    private ThemeColor GetRestColor(DrawContext context) => IsOnColor(context) ? context.GetColor(context.Ink).WithAlpha(.28f) : RestColor;

    private static bool IsOnColor(DrawContext context) => context.Ink == ThemeColor.OnAccent || context.Ink == ThemeColor.OnFault || context.Ink == ThemeColor.OnSignal;

    private static void DrawArc(ProgressBar control, DrawContext context, in ArcPlace place, PathBuilder path, double done, ThemeColor color)
    {
        var (longest, end) = (ProgressShape.GetLongest(done), place.GetAngle(done));
        using (context.Sweeping(ProgressShape.Piece, place.Center, place.Radius + 1, Top, end, longest))
        {
            place.Stroke(context, path, place.Radius, place.Thickness, Top, Math.Tau, context.GetColor(color));
        }

        // Both ends are round.
        if (done > 0)
        {
            place.DrawDot(context, Top, 0, color);
        }

        using (context.Turning(ProgressShape.Light, place.Center, place.Radius, end, longest))
        {
            if (done > 0)
            {
                place.DrawDot(context, 0, 0, color);
            }
        }
    }

    private static void DrawMiddle(ProgressBar control, DrawContext context, in ArcPlace place, ThemeColor color)
    {
        var diameter = 2 * place.Radius;
        if (diameter < Middle)
        {
            return;
        }

        context.BeginPicture();
        var icon = control.IsFailed ? Icons.Close : control.IsPaused ? Icons.Pause : control.Done == 1 ? Icons.Check : null;
        if (icon is not null)
        {
            var side = place.InnerRadius * 1.1;
            context.Icon(icon, RectF64.FromSize(place.Center.X - (side / 2), place.Center.Y - (side / 2), side, side), color);
            return;
        }

        Span<char> text = stackalloc char[16];
        if (diameter >= Large && control.Done is { } done && ProgressShape.TryWrite(done, text, out var length))
        {
            var style = context.Sizes.GetText(TextKind.Label);
            var size = Math.Floor(place.InnerRadius * .62);
            style = style with { Size = size, LineHeight = Math.Ceiling(size * 1.3) };
            var box = RectF64.FromSize(place.Center.X - place.InnerRadius, place.Center.Y - (style.LineHeight / 2), 2 * place.InnerRadius, style.LineHeight);
            context.Text(text[..length], box, style, control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff, TextAlign.Center);
        }
    }

    private sealed class Kept
    {
        private LoopPicture? _run;
        private double _line;

        public PathBuilder Path { get; } = new();

        /// <summary>Gets the arc that goes round while nobody knows how much is done.</summary>
        /// <param name="line">How thick it is, of the diameter.</param>
        public LoopPicture GetRun(double line)
        {
            // A picture is compared by reference, so it stays the same one until the ring has another size.
            const double Grid = 24;
            if (_run is null || _line != line)
            {
                (_run, _line) = (new LoopPicture(TimeSpan.FromSeconds(1.2), LoopMark.Arc((Grid - (line * Grid)) / 2, line * Grid, .28).Turn(LoopValue.Line(0, 1))), line);
            }

            return _run;
        }
    }
}
