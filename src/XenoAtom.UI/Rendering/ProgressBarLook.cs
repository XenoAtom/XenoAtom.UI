// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a <see cref="ProgressBar"/> as a bar with round ends. <see cref="ProgressBarLooks"/> has some, and an own one takes a few lines.</summary>
/// <remarks>
/// <code>
/// sealed class RainbowLook : ProgressBarLook
/// {
///     // As if all was done. The bar shows as much of it as there is.
///     protected override void DrawFill(ProgressBar control, DrawContext context, RectF64 track, ThemeColor color)
///     {
///         for (var i = 0; i &lt; 6; i++)
///         {
///             context.Fill(RectF64.FromSize(track.Left + (i * track.Width / 6), track.Top, track.Width / 6, track.Height), ThemeColor.Chart1);
///         }
///     }
/// }
///
/// var bar = new ProgressBar { Look = new RainbowLook { Height = 12 } };   // This one
/// Application.Current.Use(new RainbowLook());                             // All of them
/// </code>
/// The filling stands still, and a window with a round end opens over it. So it is drawn once, and not for each value. While nobody knows how much is done, a shorter window runs over it.
/// </remarks>
public class ProgressBarLook : ControlRenderer<ProgressBar>
{
    // The parts that move, beside those of ProgressShape: what goes back by the way of its window, so that it stands still.
    private const int StillPart = 3;
    private const int StillSecondPart = 5;
    private const int RestPart = 6;
    private const int StillRestPart = 7;
    private const int EndPart = 8;

    private const double LeastWidth = 24;

    /// <summary>Gets how high the bar is when the application has set no <see cref="Visual.Height"/>. By default 8.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not greater than 0, or not finite.</exception>
    public double Height
    {
        get;
        init => field = value > 0 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The height is greater than 0.");
    } = 8;

    /// <summary>Gets the radius of the corners. By default the ends are round.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 0.</exception>
    public double Radius
    {
        get;
        init => field = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The radius is at least 0.");
    } = double.PositiveInfinity;

    /// <summary>Gets the space between what is done and what is left. By default 0: the rest lies below all of it.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 0, or not finite.</exception>
    public double Gap
    {
        get;
        init => field = value >= 0 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The space is at least 0.");
    }

    /// <summary>Gets whether a soft light is around the front of what is done.</summary>
    public bool Glows { get; init; }

    /// <summary>Gets the color of a bar that says nothing else. By default <see cref="ThemeColor.Signal"/>.</summary>
    public ThemeColor Color { get; init; } = ThemeColor.Signal;

    /// <summary>Gets the color when all is done. By default <see cref="ThemeColor.Ok"/>, and <see cref="ThemeColor.Inherited"/> means that it stays the same.</summary>
    public ThemeColor DoneColor { get; init; } = ThemeColor.Ok;

    /// <summary>Gets the color of what is left. By default <see cref="ThemeColor.Rest"/>.</summary>
    public ThemeColor RestColor { get; init; } = ThemeColor.Rest;

    /// <inheritdoc/>
    public override SizeHints Measure(ProgressBar control, MeasureContext context)
        => new(context.RoundUp(new SizeF64(120, Height))) { Min = new SizeF64(LeastWidth, Math.Min(Height, 2)), ShrinkX = 1 };

    /// <inheritdoc/>
    public override void Render(ProgressBar control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var track = GetTrack(control, context.Bounds);
        if (track.Width > 0 && track.Height > 0)
        {
            DrawBar(control, context, track);
        }
    }

    /// <summary>Gets the color of what is done: the one of the control or of the look, and another one when the work waits, has failed or is done.</summary>
    /// <param name="control">The progress bar.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetColor(ProgressBar control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return !control.IsEffectivelyEnabled ? ThemeColor.InkOff
            : control.IsFailed ? ThemeColor.Fault
            : control.IsPaused ? ThemeColor.InkSoft
            : control.Done == 1 && !DoneColor.IsInherited ? DoneColor
            : control.Color.IsInherited ? Color : control.Color;
    }

    /// <summary>Gets whether something repeats in the bar now: not when the work waits, has failed or is done.</summary>
    /// <param name="control">The progress bar.</param>
    /// <returns><see langword="true"/> while it is at work.</returns>
    protected static bool IsAtWork(ProgressBar control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return ProgressShape.Runs(control);
    }

    /// <summary>Gets the place of the bar.</summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="bounds">The place of the control.</param>
    /// <returns>All of its width, in the middle of its height.</returns>
    protected virtual RectF64 GetTrack(ProgressBar control, RectF64 bounds)
    {
        ArgumentNullException.ThrowIfNull(control);
        var height = double.IsNaN(control.Height) ? Math.Min(Height, bounds.Height) : bounds.Height;
        return RectF64.FromSize(bounds.Left, Visual.Round(bounds.Top + ((bounds.Height - height) / 2), control.SystemWindow!.Scale), bounds.Width, height);
    }

    /// <summary>Draws what is left. It is seen on the whole track, or with a <see cref="Gap"/> only where nothing is done.</summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="track">The place of the bar.</param>
    protected virtual void DrawRest(ProgressBar control, DrawContext context, RectF64 track)
    {
        context.Fill(track, GetRadius(track), RestColor);
    }

    /// <summary>Draws what is done, as if it was all. The bar shows as much of it as there is.</summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="track">The place of the bar.</param>
    /// <param name="color">The color, see <see cref="GetColor"/>.</param>
    protected virtual void DrawFill(ProgressBar control, DrawContext context, RectF64 track, ThemeColor color)
    {
        context.Fill(track, color);
    }

    /// <summary>Draws the part up to <see cref="ProgressBar.SecondValue"/>, as if it was all. It lies below what is done.</summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="track">The place of the bar.</param>
    /// <param name="color">The color, which is weaker than the one of what is done.</param>
    protected virtual void DrawSecond(ProgressBar control, DrawContext context, RectF64 track, ThemeColor color) => context.Fill(track, color);

    /// <summary>Draws something around the front of what is done. It moves with it. By default a light when it <see cref="Glows"/>.</summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="front">The place of the last piece, as wide as it is high.</param>
    /// <param name="color">The color.</param>
    protected virtual void DrawFront(ProgressBar control, DrawContext context, RectF64 front, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (Glows && !control.IsPaused && !control.IsFailed && control.IsEffectivelyEnabled)
        {
            var light = context.GetColor(color);
            var strength = context.Theme.Mode switch { ThemeMode.Dark => .75f, ThemeMode.Light => .5f, _ => 0 };
            context.Shadow(front, front.Height / 2, new Shadow { Color = light.WithAlpha(light.A * strength), Blur = Math.Max(8, front.Height * 1.25) });
        }
    }

    /// <summary>Lets something that is drawn in <see cref="DrawFill"/> travel, such as stripes, while the bar is at work. Otherwise it stands still.</summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="way">How far it goes, to the side to which the text goes. What is drawn looks the same there as at the start, so nobody sees that it begins again.</param>
    /// <param name="period">How long the way takes at normal speed.</param>
    /// <returns>The scope. Get <see cref="DrawContext.Recorder"/> again in it and after it.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="way"/> is not finite, or <paramref name="period"/> takes no time.</exception>
    protected static PartScope Travel(ProgressBar control, DrawContext context, double way, TimeSpan period)
    {
        ArgumentNullException.ThrowIfNull(control);
        return IsAtWork(control) ? context.Looping(default, new PointF64(control.IsRightToLeft ? -way : way, 0), ProgressShape.GetLoop(control, period)) : default;
    }

    /// <summary>Gets a color for a text on another one.</summary>
    private protected static ThemeColor GetInkOn(DrawContext context, ThemeColor ground)
    {
        if (ground == ThemeColor.Signal || ground == ThemeColor.Accent || ground == ThemeColor.Fault)
        {
            return ground == ThemeColor.Signal ? ThemeColor.OnSignal : ground == ThemeColor.Accent ? ThemeColor.OnAccent : ThemeColor.OnFault;
        }

        var color = context.GetColor(ground);
        return LoopPainter.GetContrast(Colors.White, color) > 1 / LoopPainter.GetContrast(Colors.Black, color) ? Colors.White : Colors.Black;
    }

    /// <summary>Gets the radius of the corners for a place.</summary>
    /// <param name="place">The place.</param>
    /// <returns>The radius, not more than half of the shorter side.</returns>
    protected double GetRadius(RectF64 place) => Math.Min(Radius, Math.Min(place.Width, place.Height) / 2);

    /// <summary>Gets whether a sign for a pause or a failure is at the end of what is done.</summary>
    /// <param name="control">The progress bar.</param>
    private protected virtual bool HasSign(ProgressBar control) => true;

    /// <summary>Gets how much shorter the filling is at each end, for the round ends that a look draws itself.</summary>
    private protected virtual double Inset => 0;

    /// <summary>Gets whether the filling goes with the piece that runs. Otherwise it stands still, and the piece is a window over it.</summary>
    private protected virtual bool RunsWithPiece => false;

    /// <summary>Draws the ends of a piece that has an <see cref="Inset"/>.</summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="track">The place of the bar.</param>
    /// <param name="x">Where it is drawn.</param>
    /// <param name="shift">How far the part in which it is drawn moves it over the filling when it rests, or <see langword="null"/> when it stays at its place on the filling.</param>
    /// <param name="color">The color.</param>
    private protected virtual void DrawRoundEnd(ProgressBar control, DrawContext context, RectF64 track, double x, double? shift, ThemeColor color)
    {
    }

    /// <summary>Draws the bar in a place.</summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="track">The place.</param>
    private protected virtual void DrawBar(ProgressBar control, DrawContext context, RectF64 track)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (radius, color) = (GetRadius(track), GetColor(control));
        var (known, end) = control.GetMoments();

        // With round ends what has begun is at least a dot.
        var least = Math.Max(3, 2 * radius);
        var hasSign = HasSign(control);
        var room = hasSign ? Math.Min(track.Width, ProgressShape.GetSignRoom(control, track.Height)) : 0;
        var isCut = hasSign && ProgressShape.IsCut(control, track.Height);
        var part = ProgressShape.GetDone(control, room, isCut);
        var ways = part is { } value ? ProgressShape.GetWays(value, track.Width, room, least) : default;
        if (!isCut)
        {
            // The rest begins after the sign.
            DrawRest(control, context, track, radius, least, color, part, ways.Sign, room > 0 ? Math.Max(Gap, ProgressShape.SignGap) : Gap);
        }

        if (part is not { } done)
        {
            DrawPiece(control, context, track, radius, color, room, known: null);
            ProgressShape.Wait(control, context, ProgressShape.Light, track.Width);
            ProgressShape.Wait(control, context, ProgressShape.Piece, track.Width);

            // The part in it goes back by the same way.
            ProgressShape.Follow(control, context, StillPart, 0, track.Width + ProgressShape.Beside).Dispose();
            if (Inset > 0)
            {
                ProgressShape.Wait(control, context, EndPart, track.Width);
            }

            return;
        }

        if (ProgressShape.RunsOut(control, context, known))
        {
            DrawPiece(control, context, track, radius, color, room: 0, known);
        }

        // It goes with the front also when it is not seen, so that it is there when it is.
        using (ProgressShape.Follow(control, context, ProgressShape.Light, done, ways.Sign))
        {
            if (done > 0)
            {
                var side = Math.Min(track.Height, track.Width);
                DrawFront(control, context, RectF64.FromSize(control.IsRightToLeft ? track.Left : track.Right - side, track.Top, side, track.Height), color);
                if (room > 0)
                {
                    ProgressShape.DrawSign(control, context, track, color);
                }
            }
        }

        // The filling ends before the sign.
        var way = ways.Piece;
        var sign = control.IsRightToLeft ? -1 : 1;
        if (way > -track.Width && Inset > 0)
        {
            var (start, last) = control.IsRightToLeft ? (track.Right, track.Left) : (track.Left, track.Right);
            DrawRoundEnd(control, context, track, start + (sign * Inset), shift: null, color);
            using (ProgressShape.Follow(control, context, EndPart, done, way))
            {
                // When all is done, the part goes a little beside the end.
                DrawRoundEnd(control, context, track, last - (sign * (Inset + Math.Max(0, way))), sign * Math.Min(0, way), color);
            }
        }

        using (context.ClippingRound(GetInner(track), Inset > 0 ? 0 : radius))
        {
            using (ProgressShape.Follow(control, context, ProgressShape.Piece, done, way))
            using (context.ClippingRound(GetWindow(control, track, Inset), Inset > 0 ? 0 : radius))
            using (ProgressShape.Follow(control, context, StillPart, done, -way))
            {
                DrawFill(control, context, track, color);
            }

            if (end is { } ended)
            {
                DrawGlint(control, context, track, ended, color);
            }
        }
    }

    /// <summary>Lets a light run once over a bar that has just become full.</summary>
    private protected void DrawGlint(ProgressBar control, DrawContext context, RectF64 track, TimeSpan ended, ThemeColor color)
    {
        for (var i = 0; i < ProgressShape.Glints; i++)
        {
            var light = color;
            using (ProgressShape.Glint(control, context, track, ended, i, ref light))
            {
                DrawFill(control, context, track, light);
            }
        }
    }

    /// <summary>Draws the piece that runs while nobody knows how much is done, or stands in the middle, or runs out since somebody knows.</summary>
    private void DrawPiece(ProgressBar control, DrawContext context, RectF64 track, double radius, ThemeColor color, double room, TimeSpan? known)
    {
        var piece = GetPiece(track);
        if (known is null && !IsAtWork(control))
        {
            piece = piece.Offset(new SizeF64((track.Width - piece.Width) / 2, 0));
            if (room > 0)
            {
                ProgressShape.DrawSign(control, context, piece, color);
                piece = control.IsRightToLeft ? new RectF64(piece.Left + room, piece.Top, piece.Right, piece.Bottom) : new RectF64(piece.Left, piece.Top, piece.Right - room, piece.Bottom);
            }

            DrawEnds(control, context, track, piece, color);
            using (context.ClippingRound(GetInner(piece), Inset > 0 ? 0 : radius))
            {
                DrawFill(control, context, track, color);
            }

            return;
        }

        piece = control.IsRightToLeft ? piece.Offset(new SizeF64(track.Width - piece.Width, 0)) : piece;
        using (context.ClippingRound(track, radius))
        using (Run(control, context, track.Width, piece.Width, known, goesBack: false))
        {
            DrawEnds(control, context, track, piece, color);
            using (context.ClippingRound(GetInner(piece), Inset > 0 ? 0 : radius))
            using (RunsWithPiece ? default : Run(control, context, track.Width, piece.Width, known, goesBack: true))
            {
                DrawFill(control, context, track, color);
            }
        }
    }

    private static PartScope Run(ProgressBar control, DrawContext context, double length, double piece, TimeSpan? known, bool goesBack)
        => known is { } start ? ProgressShape.RunOut(control, context, length, piece, start, goesBack)
            : goesBack ? ProgressShape.RunBack(control, context, length, piece)
            : ProgressShape.Run(control, context, length, piece);

    private RectF64 GetInner(RectF64 place) => new(place.Left + Inset, place.Top, place.Right - Inset, place.Bottom);

    private void DrawEnds(ProgressBar control, DrawContext context, RectF64 track, RectF64 place, ThemeColor color)
    {
        if (Inset > 0)
        {
            DrawRoundEnd(control, context, track, place.Left + Inset, shift: null, color);
            DrawRoundEnd(control, context, track, place.Right - Inset, shift: null, color);
        }
    }

    private void DrawRest(ProgressBar control, DrawContext context, RectF64 track, double radius, double least, ThemeColor color, double? part, double way, double gap)
    {
        if (gap == 0)
        {
            DrawRest(control, context, track);
            DrawSecond(control, context, track, radius, least, color);
            return;
        }

        // Only what is beside the piece, with round ends of its own.
        var sign = control.IsRightToLeft ? -1 : 1;
        if (part is { } done)
        {
            using (context.ClippingRound(track, radius))
            using (ProgressShape.Follow(control, context, RestPart, done, way))
            using (context.ClippingRound(track.Offset(new SizeF64(sign * (track.Width + (done > 0 ? gap : 0)), 0)), radius))
            using (ProgressShape.Follow(control, context, StillRestPart, done, -way))
            {
                DrawRest(control, context, track);
                DrawSecond(control, context, track, radius, least, color);
            }

            return;
        }

        ProgressShape.Wait(control, context, RestPart, track.Width);
        ProgressShape.Follow(control, context, StillRestPart, 0, track.Width + ProgressShape.Beside).Dispose();
        var (piece, runs) = (GetPiece(track), IsAtWork(control));
        var start = !runs ? track.Center.X - (piece.Width / 2) : control.IsRightToLeft ? track.Right - piece.Width : track.Left;
        using (context.ClippingRound(track, radius))
        {
            // The one before the piece, and the one after it.
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0 ? start - gap - track.Width : start + piece.Width + gap;
                using (runs ? ProgressShape.Run(control, context, track.Width, piece.Width) : default)
                using (context.ClippingRound(RectF64.FromSize(left, track.Top, track.Width, track.Height), radius))
                using (runs ? ProgressShape.RunBack(control, context, track.Width, piece.Width) : default)
                {
                    DrawRest(control, context, track);
                }
            }
        }
    }

    private void DrawSecond(ProgressBar control, DrawContext context, RectF64 track, double radius, double least, ThemeColor color)
    {
        if (control.SecondDone is not { } second)
        {
            return;
        }

        using (context.ClippingRound(track, radius))
        using (ProgressShape.Follow(control, context, ProgressShape.Second, second, track.Width, least))
        using (context.ClippingRound(GetWindow(control, track, inset: 0), radius))
        using (ProgressShape.FollowBack(control, context, StillSecondPart, second, track.Width, least))
        {
            DrawSecond(control, context, track, context.GetColor(color).WithAlpha(ProgressShape.SecondStrength));
        }
    }

    // As long as the track, and a little beside the end when all is done, where it must still cover the start.
    private static RectF64 GetWindow(ProgressBar control, RectF64 track, double inset)
        => control.IsRightToLeft ? new RectF64(track.Left + inset, track.Top, track.Right - ProgressShape.Start, track.Bottom) : new RectF64(track.Left + ProgressShape.Start, track.Top, track.Right - inset, track.Bottom);

    private static RectF64 GetPiece(RectF64 track) => RectF64.FromSize(track.Left, track.Top, Math.Max(Math.Min(track.Width, 2 * track.Height), track.Width / 3), track.Height);
}
