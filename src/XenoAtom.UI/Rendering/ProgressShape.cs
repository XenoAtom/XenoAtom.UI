// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>How a progress bar moves, the same in each skin. All places count from the start of the line of text.</summary>
internal static class ProgressShape
{
    /// <summary>The solid piece among the moving parts of a bar.</summary>
    public const int Piece = 1;

    /// <summary>The piece up to the second value.</summary>
    public const int Second = 4;

    /// <summary>How strong the color of the second value is.</summary>
    public const float SecondStrength = .32f;

    /// <summary>The light at its front.</summary>
    public const int Light = 2;

    /// <summary>The height from which on there is room for a sign.</summary>
    public const double LeastSign = 7;

    // An end that rests at the end of the track goes a little further, so that nothing of its smooth edge is seen there.
    public const double Beside = 1;

    /// <summary>Where a piece begins that is as long as the track. It must still cover the start of the track when it has gone beside the end.</summary>
    public const double Start = -2 * Beside;

    /// <summary>Gets how long a piece takes from one end to the other when nobody knows how long the work takes: three beats.</summary>
    public static Motion Way => new(3 * Motion.Quarter.Duration);

    /// <summary>Gets the color of the bar of a skin.</summary>
    public static ThemeColor GetColor(ProgressBar control)
        => control.IsFailed ? ThemeColor.Fault : control.IsPaused ? ThemeColor.InkSoft : control.Done == 1 ? ThemeColor.Ok : control.Color.IsInherited ? ThemeColor.Signal : control.Color;

    /// <summary>Gets the room that the sign for a pause or a failure needs at the end of the piece, with the space before it. So the two differ from work not only by a color.</summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="height">The height of the bar.</param>
    /// <returns>The room, or 0 while the work goes on.</returns>
    public static double GetSignRoom(ProgressBar control, double height)
        => !control.IsPaused && !control.IsFailed ? 0
            : height >= LeastSign ? GetSignSize(height) + 3

            // A thin one has two marks for a pause. When it has failed, the bar ends where the work has ended.
            : control.IsFailed ? 0 : 4 * Math.Max(2, height);

    /// <summary>Draws the sign at the end of a place: two marks for a pause, and a cross for a failure.</summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the bar. The sign is at the end of the line of text.</param>
    /// <param name="color">The color.</param>
    public static void DrawSign(ProgressBar control, DrawContext context, RectF64 place, ThemeColor color)
    {
        if (!control.IsPaused && !control.IsFailed)
        {
            return;
        }

        if (place.Height >= LeastSign)
        {
            var size = GetSignSize(place.Height);
            DrawSign(control.IsFailed, context, RectF64.FromSize(control.IsRightToLeft ? place.Left : place.Right - size, place.Center.Y - (size / 2), size, size), color);
        }
        else if (!control.IsFailed)
        {
            var mark = Math.Max(2, place.Height);
            for (var i = 0; i < 2; i++)
            {
                var left = control.IsRightToLeft ? place.Left + (2 * i * mark) : place.Right - (((2 * i) + 1) * mark);
                context.Fill(RectF64.FromSize(left, place.Top, mark, place.Height), color);
            }
        }
    }

    /// <summary>Draws the sign in a square. An icon would have lines that are too thin at this size.</summary>
    public static void DrawSign(bool isFailed, DrawContext context, RectF64 square, ThemeColor color)
    {
        var size = square.Width;
        if (!isFailed)
        {
            var mark = Math.Max(2, size * .3);
            context.Fill(RectF64.FromSize(square.Left + (size * .08), square.Top, mark, size), Math.Min(1, mark / 3), color);
            context.Fill(RectF64.FromSize(square.Right - (size * .08) - mark, square.Top, mark, size), Math.Min(1, mark / 3), color);
            return;
        }

        var inner = square.Deflate(size * .12);
        var stroke = new Stroke(Math.Max(1.6, size * .2)) { Cap = LineCap.Round };
        context.Recorder.StrokeLine(inner.TopLeft, inner.BottomRight, stroke, context.GetColor(color), context.Transform);
        context.Recorder.StrokeLine(inner.TopRight, inner.BottomLeft, stroke, context.GetColor(color), context.Transform);
    }

    private static double GetSignSize(double height) => Math.Min(height, 10);

    /// <summary>The space between a sign and what is left. Nothing lies below a sign, so that it is clear on each ground.</summary>
    public const double SignGap = 3;

    /// <summary>
    /// Gets how much of the bar is filled, or <see langword="null"/> when nobody knows. A failure of which nobody knows how much was done fills a bar with a sign. In a thin one it is a piece in the
    /// middle, because a full bar would differ from one that is done only by its color.
    /// </summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="room">
    /// The room of the sign, see <see cref="GetSignRoom"/>. Work that waits or has failed before anything was done counts as begun: otherwise nobody would see that it does.
    /// </param>
    /// <param name="isCut">Whether the bar only ends where the work has failed, see <see cref="IsCut"/>. Then it is not quite full at its end.</param>
    public static double? GetDone(ProgressBar control, double room, bool isCut = false)
        => (control.Done ?? (control.IsFailed && !isCut ? 1 : null)) is not { } done ? null
            : done == 0 && (room > 0 || control.IsFailed) ? double.Epsilon
            : done == 1 && isCut ? Math.BitDecrement(1d)
            : done;

    /// <summary>Gets whether a bar has failed and is too thin for a sign. Then nothing is left of it after the place where the work has failed.</summary>
    public static bool IsCut(ProgressBar control, double height) => control.IsFailed && height < LeastSign;

    /// <summary>Gets how far the end of the piece and the end of its sign are from the end of the track. The piece ends before the sign, so the sign is whole at each value.</summary>
    /// <param name="done">How much is done, see <see cref="GetDone"/>.</param>
    /// <param name="length">The length of the track.</param>
    /// <param name="room">The room of the sign, or 0. Then both are the same.</param>
    /// <param name="least">What is seen at least of the work that has begun, and of the work that is left.</param>
    /// <returns>Both are less than 0, or a little more when all is done.</returns>
    public static (double Piece, double Sign) GetWays(double done, double length, double room, double least)
    {
        if (room == 0)
        {
            var way = GetWay(done, length, least);
            return (way, way);
        }

        // Nothing is done yet: the sign stands alone at the start.
        var begun = Math.Min(length, room + least);
        var end = done <= double.Epsilon ? room : done == 1 ? length : Math.Clamp(done * length, begun, Math.Max(begun, length - least));
        return (end > room ? end - room - length : GetWay(0, length, least), Math.Min(end, length) - length);
    }

    /// <summary>Gets the part of the track on which nothing of the rest is drawn, because the sign is there. It counts from the start of the line of text.</summary>
    /// <param name="control">The progress bar, which has a sign.</param>
    /// <param name="length">The length of the track.</param>
    /// <param name="room">The room of the sign.</param>
    /// <param name="least">What is seen at least of the work that has begun.</param>
    /// <param name="piece">The length of the piece that stands in the middle when nobody knows how much is done.</param>
    public static (double Start, double End) GetSignPlace(ProgressBar control, double length, double room, double least, double piece)
    {
        var end = GetDone(control, room) is { } done ? length + GetWays(done, length, room, least).Sign : GetRest(length, piece) + piece;
        return (end - room, Math.Min(length, end + SignGap));
    }

    /// <summary>The number of windows in each other that make the light at the end.</summary>
    public const int Glints = 8;

    /// <summary>
    /// Lets a filling be seen through one of the windows that run once over a bar that has just become full. Each inner one shows it a little lighter, so together they are a soft light, on each
    /// shape.
    /// </summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="track">The place of the bar.</param>
    /// <param name="ended">When it became full.</param>
    /// <param name="index">The number of the window, from 0 on.</param>
    /// <param name="color">The color of the bar, and then the one for this window.</param>
    public static GlintScope Glint(ProgressBar control, DrawContext context, RectF64 track, TimeSpan ended, int index, ref ThemeColor color)
    {
        const double Strength = .3;
        color = Color.Lerp(context.GetColor(color), Colors.White, Strength * (index + 1) / Glints, ColorSpace.Oklab);

        // As wide as the light is at least so strong. It rises and falls as a wave.
        var half = Math.Max(20, track.Height * 2.5);
        var width = 2 * half * Math.Acos((2 * (index + .5) / Glints) - 1) / Math.PI;
        var (from, to) = control.IsRightToLeft ? (track.Width + half, -half) : (-half, track.Width + half);
        var (start, end) = (ended + Motion.Eighth.Duration, ended + Motion.Eighth.Duration + (1.2 * Motion.Quarter.Duration));
        return new GlintScope(
            context.Passing([new(start, new PointF64(from, 0)), new(end, new PointF64(to, 0))]),
            context.Clipping(RectF64.FromSize(track.Left - (width / 2), track.Top, width, track.Height)),
            context.Passing([new(start, new PointF64(-from, 0)), new(end, new PointF64(-to, 0))]));
    }

    /// <summary>Lets something that is drawn as if all was done go to where the work is now.</summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="part"><see cref="Piece"/> or <see cref="Light"/>.</param>
    /// <param name="done">How much is done, from 0 to 1.</param>
    /// <param name="length">The length of the track.</param>
    /// <param name="least">What is seen at least of the work that has begun, and of the work that is left.</param>
    public static PartScope Follow(ProgressBar control, DrawContext context, int part, double done, double length, double least)
        => Follow(control, context, part, done, GetWay(done, length, least));

    /// <param name="control">The progress bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="part">The number of the part.</param>
    /// <param name="done">How much is done, from 0 to 1.</param>
    /// <param name="way">How far it goes, see <see cref="GetWays"/>.</param>
    /// <inheritdoc cref="Follow(ProgressBar, DrawContext, int, double, double, double)"/>
    public static PartScope Follow(ProgressBar control, DrawContext context, int part, double done, double way)
        => context.Following(part, GetOffset(control, way), GetLongest(done));

    /// <summary>Lets a part wait beside the start of the track while nobody knows how much is done. So what is done grows from there when somebody knows.</summary>
    public static void Wait(ProgressBar control, DrawContext context, int part, double length) => Follow(control, context, part, 0, GetWay(0, length, 0)).Dispose();

    /// <summary>Lets something in a part of <see cref="Follow(ProgressBar, DrawContext, int, double, double, double)"/> go back by the same way, so that it stands still.</summary>
    /// <inheritdoc cref="Follow(ProgressBar, DrawContext, int, double, double, double)"/>
    public static PartScope FollowBack(ProgressBar control, DrawContext context, int part, double done, double length, double least)
        => context.Following(part, GetOffset(control, -GetWay(done, length, least)), GetLongest(done));

    /// <summary>Gets a time for something that repeats, such as stripes, at the speed of the bar.</summary>
    public static Motion GetLoop(ProgressBar control, TimeSpan period) => new(period / GetSpeed(control));

    /// <summary>Gets how long the way to a value takes at most. Nobody waits for the last step.</summary>
    public static Motion GetLongest(double done) => done == 1 ? Motion.Grace : Motion.Eighth;

    private static double GetWay(double done, double length, double least)
    {
        least = Math.Min(least, length / 2);
        return done switch
        {
            0 => -length - Beside,
            1 => Beside,
            _ => Math.Clamp(done * length, least, length - least) - length,
        };
    }

    /// <summary>Lets a piece that is drawn at the start of the track run through it, from beside the start to beside the end.</summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="length">The length of the track.</param>
    /// <param name="piece">The length of the piece.</param>
    public static PartScope Run(ProgressBar control, DrawContext context, double length, double piece)
        => context.Looping(GetOffset(control, -piece - Beside), GetOffset(control, length + Beside), GetPeriod(control));

    /// <summary>Lets something in a part of <see cref="Run"/> go back by the same way, so that it stands still.</summary>
    /// <inheritdoc cref="Run"/>
    public static PartScope RunBack(ProgressBar control, DrawContext context, double length, double piece)
        => context.Looping(GetOffset(control, piece + Beside), GetOffset(control, -length - Beside), GetPeriod(control));

    /// <summary>Lets the piece of <see cref="Run"/> go on to the end of the track when somebody knows how much is done. So it does not vanish in the middle.</summary>
    /// <param name="control">The progress bar.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="length">The length of the track.</param>
    /// <param name="piece">The length of the piece.</param>
    /// <param name="known">When it was known.</param>
    /// <param name="goesBack">Whether this is what goes back in the piece, see <see cref="RunBack"/>.</param>
    public static PartScope RunOut(ProgressBar control, DrawContext context, double length, double piece, TimeSpan known, bool goesBack = false)
    {
        var period = GetPeriod(control).Duration / context.MotionSpeed;
        var place = LoopPainter.GetPart(known, TimeSpan.Zero, period);
        var (from, to) = (double.Lerp(-piece - Beside, length + Beside, place), length + Beside);
        var sign = goesBack ? -1 : 1;
        return context.Passing([new(known, GetOffset(control, sign * from)), new(known + ((1 - place) * period), GetOffset(control, sign * to))]);
    }

    /// <summary>Gets whether there is still something to see of <see cref="RunOut"/>.</summary>
    public static bool RunsOut(ProgressBar control, DrawContext context, TimeSpan? known)
    {
        var application = control.SystemWindow!.Application!;
        return known is { } start && control.Speed > 0 && !application.TracksReducedMotion && context.MotionSpeed > 0
            && Hosting.ApplicationInfo.GetTime(application.TimeProvider) < start + (GetPeriod(control).Duration / context.MotionSpeed);
    }

    private static Motion GetPeriod(ProgressBar control) => new(Way.Duration / GetSpeed(control));

    /// <summary>Gets the speed of what repeats, or 0 when it stands still. A loop that nobody lives to see the end of is too long for a clock.</summary>
    public static double GetSpeed(ProgressBar control) => control.Speed > 0 ? Math.Clamp(control.Speed, .001, 100) : 0;

    /// <summary>Gets whether something repeats now: not when the work waits, has failed or is done.</summary>
    public static bool Runs(ProgressBar control) => !control.IsPaused && !control.IsFailed && control.Done != 1 && control.Speed > 0 && control.IsEffectivelyEnabled;

    /// <summary>Gets where a piece of a length stands that does not run: in the middle.</summary>
    public static double GetRest(double length, double piece) => (length - piece) / 2;

    /// <summary>Gets a place that counts from the start of the line of text as one in the control.</summary>
    public static RectF64 Mirror(ProgressBar control, DrawContext context, RectF64 place)
        => control.IsRightToLeft ? new RectF64(context.Bounds.Right - place.Right, place.Top, context.Bounds.Right - place.Left, place.Bottom) : place;

    /// <summary>Writes how much is done, such as "42 %".</summary>
    public static bool TryWrite(double done, Span<char> text, out int length)
        => ProgressBar.GetShownPart(done).TryFormat(text, out length, "P0", System.Globalization.CultureInfo.CurrentCulture);

    private static PointF64 GetOffset(ProgressBar control, double way) => new(control.IsRightToLeft ? -way : way, 0);
}

/// <summary>A window that runs over a filling that stands still.</summary>
internal readonly ref struct GlintScope(PartScope way, PartScope window, PartScope back)
{
    private readonly PartScope _way = way;
    private readonly PartScope _window = window;
    private readonly PartScope _back = back;

    public void Dispose()
    {
        _back.Dispose();
        _window.Dispose();
        _way.Dispose();
    }
}
