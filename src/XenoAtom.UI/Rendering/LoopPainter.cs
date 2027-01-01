// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a <see cref="LoopPicture"/> at a moment. The window thread uses it, so it takes everything from values.</summary>
internal sealed class LoopPainter : FigurePainter
{
    // With less motion it only fades, so slowly that nothing seems to move.
    private const double CalmLow = .4;
    private static readonly TimeSpan s_calmPeriod = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan s_calmStep = TimeSpan.FromMilliseconds(50);

    // One that is not higher than this, in pixels, leaves out refreshes of the display as long as 60 pictures in a second remain. All are equally far apart, so 144 Hz gives 72. A display with
    // "120 Hz" can have 119.88, which counts too.
    private const double SmallSize = 80;
    private static readonly TimeSpan s_picture = TimeSpan.FromSeconds(1d / 59);

    // So many pieces for each wave are round also in a large one.
    private const int PiecesOfWave = 12;

    public static LoopPainter Default { get; } = new();

    /// <summary>Gets the part of the loop at a moment.</summary>
    public static double GetPart(TimeSpan time, TimeSpan start, TimeSpan period)
    {
        // Also a time before the start has a place in a loop.
        var place = (time.Ticks - start.Ticks) % period.Ticks;
        return (place < 0 ? place + period.Ticks : place) / (double)period.Ticks;
    }

    /// <summary>Gets the contrast of a color to its ground: more than 1 when it is lighter, and less when it is darker. The ground shines through a color that is not opaque.</summary>
    public static double GetContrast(Color color, Color ground)
    {
        var light = GetLight(ground);
        return (double.Lerp(light, GetLight(color), Math.Clamp(color.A, 0, 1)) + .05) / (light + .05);
    }

    /// <summary>
    /// Gets how opaque something is that has a part of the contrast of its color. The same alpha is much weaker on a light ground than on a dark one: a sixth has a contrast of 2.2 there and
    /// of 1.1 here.
    /// </summary>
    /// <param name="strength">The part of the contrast, from 0 to 1.</param>
    /// <param name="contrast">What <see cref="GetContrast"/> says.</param>
    public static double GetAlpha(double strength, double contrast)
        => Math.Abs(contrast - 1) < .01 ? strength : (Math.Pow(contrast, strength) - 1) / (contrast - 1);

    private static double GetLight(Color color) => (.2126 * Math.Max(0, color.R)) + (.7152 * Math.Max(0, color.G)) + (.0722 * Math.Max(0, color.B));

    public override RectF64 GetBounds(in SceneFigure figure)
    {
        var (picture, center) = (Unsafe.As<LoopPicture>(figure.Look!), figure.Place.Center);
        if (picture.Extent is not { } extent)
        {
            return new RectF64(center, center);
        }

        var scale = GetScale(picture, figure.Place);
        var (left, right) = IsMirrored(figure, picture) ? (-extent.Right, -extent.Left) : (extent.Left, extent.Right);

        // The sides of a bar go to whole pixels.
        return new RectF64(center.X + (left * scale) - 1, center.Y + (extent.Top * scale) - .5, center.X + (right * scale) + 1, center.Y + (extent.Bottom * scale) + .5);
    }

    public override TimeSpan GetNextChange(in SceneFigure figure, TimeSpan time, double pixels, out bool isInStep)
    {
        isInStep = false;
        if (figure.Period <= TimeSpan.Zero)
        {
            return TimeSpan.MaxValue;
        }

        if (figure.IsCalm)
        {
            return new TimeSpan(((time.Ticks / s_calmStep.Ticks) + 1) * s_calmStep.Ticks);
        }

        isInStep = figure.Place.Height * pixels <= SmallSize;
        return isInStep ? time + s_picture : time;
    }

    public override void Draw(in SceneFigure figure, PictureRecorder recorder, PathBuilder path, in Matrix3x2F64 transform, double pixels, TimeSpan time, bool rests, SceneCollector? collector)
    {
        var picture = Unsafe.As<LoopPicture>(figure.Look!);
        var place = figure.Place;
        var scale = GetScale(picture, place);
        if (!(scale > 0))
        {
            return;
        }

        var opacity = 1d;
        var part = figure.Rest;
        if (!rests && figure.Period > TimeSpan.Zero)
        {
            if (figure.IsCalm)
            {
                var step = new TimeSpan(time.Ticks / s_calmStep.Ticks * s_calmStep.Ticks);
                opacity = LoopValue.Wave(1, CalmLow).GetValue(GetPart(step, default, s_calmPeriod));
            }
            else
            {
                part = GetPart(time, figure.Start, figure.Period);
            }
        }

        var grid = Matrix3x2F64.CreateScale(IsMirrored(figure, picture) ? -scale : scale, scale) * Matrix3x2F64.CreateTranslation(place.Center.X, place.Center.Y) * transform;
        var tails = Unsafe.As<LoopTails?>(figure.Colors);
        for (var i = 0; i < picture.Marks.Length; i++)
        {
            var mark = picture.Marks[i];
            var now = part - mark.Later;
            var visible = GetAlpha(Math.Clamp(mark.Strength.GetValue(now), 0, 1) * opacity, figure.Contrast);
            var size = mark.Scaled.GetValue(now);
            if (visible > .003 && size > 0)
            {
                var paint = tails?.Paints[i] is { } tail ? new Paint(tail) : new Paint(figure.Color);

                // The picture mirrors all icons or none, and only one with a direction is another one from right to left.
                var isFlipped = figure.IsRightToLeft && mark.Drawing is { } icon && icon.IsDirectional != picture.IsDirectional;
                DrawMark(mark, now, size, isFlipped, paint.MultiplyOpacity(visible), new Paint(figure.Color).MultiplyOpacity(visible), recorder, path, grid, pixels);
            }
        }
    }

    private static double GetScale(LoopPicture picture, RectF64 place) => Math.Min(place.Width / picture.Width, place.Height / picture.Height);

    private static bool IsMirrored(in SceneFigure figure, LoopPicture picture) => figure.IsRightToLeft && picture.IsDirectional;

    private static void DrawMark(LoopMark mark, double now, double size, bool isFlipped, Paint paint, Paint head, PictureRecorder recorder, PathBuilder path, in Matrix3x2F64 grid, double pixels)
    {
        var (width, height, line) = (size * mark.Width.GetValue(now), mark.Height.GetValue(now), mark.Line.GetValue(now));
        if (!(width > 0) || (line <= 0 && mark.Shape is LoopShape.Arc or LoopShape.Tail or LoopShape.Wave) || (height <= 0 && mark.Shape == LoopShape.Bar))
        {
            return;
        }

        var (turn, orbit) = (mark.Turned.GetValue(now), mark.Seat + mark.Orbited.GetValue(now));
        var center = new PointF64(mark.Place.X + mark.Left.GetValue(now), mark.Place.Y + mark.Top.GetValue(now) - mark.Away.GetValue(now));
        var matrix = Matrix3x2F64.CreateTranslation(center.X, center.Y);
        matrix = turn == 0 ? matrix : Matrix3x2F64.CreateRotation(Math.Tau * turn, mark.Pivot) * matrix;
        matrix = (orbit == 0 ? matrix : matrix * Matrix3x2F64.CreateRotation(Math.Tau * orbit)) * grid;
        switch (mark.Shape)
        {
            case LoopShape.Dot:
                recorder.FillEllipse(RectF64.FromSize(-width / 2, -width / 2, width, width), paint, matrix);
                break;
            case LoopShape.Bar:
                height *= size;
                var bar = RectF64.FromSize(-width / 2, -height / 2, width, height);
                if (matrix.IsScaleTranslation && mark.Left.IsConstant && mark.Width.IsConstant && mark.Scaled.IsConstant)
                {
                    bar = Sharpen(bar, matrix, pixels);
                }

                recorder.FillRoundedRect(new RoundedRectF64(bar, Math.Clamp(line, 0, Math.Min(bar.Width, bar.Height) / 2)), paint, matrix);
                break;
            case LoopShape.Arc when height >= 1:
                recorder.StrokeEllipse(RectF64.FromSize(-width, -width, 2 * width, 2 * width), new Stroke(line), paint, matrix);
                break;
            case LoopShape.Arc when height > 0:
                path.Clear().ArcAround(default, width, -Math.PI / 2, Math.Tau * height);
                recorder.Stroke(path, new Stroke(line) { Cap = LineCap.Round }, paint, matrix);
                break;
            case LoopShape.Tail:
                // The colors turn around the middle, so they fit each radius.
                // It goes on a little below its head, so that no seam is seen between them.
                path.Clear().ArcAround(default, width, -Math.PI / 2, Math.Tau * Math.Min(1, height + .008));
                recorder.Stroke(path, new Stroke(line), paint, matrix);
                var (sin, cos) = Math.SinCos(Math.Tau * height);
                path.Clear().ArcAround(new PointF64(width * sin, -width * cos), line / 2, (Math.Tau * height) - (Math.PI / 2), Math.PI).Close();
                recorder.Fill(path, head, matrix);
                break;
            case LoopShape.Wave:
                AddWave(path.Clear(), width, height * size, mark.Count, now);
                recorder.Stroke(path, new Stroke(line) { Cap = LineCap.Round, Join = LineJoin.Round }, paint, matrix);
                break;
            case LoopShape.Icon when mark.Drawing is { } icon:
                var scale = width / icon.Grid;
                matrix = new Matrix3x2F64(isFlipped ? -scale : scale, 0, 0, scale, isFlipped ? width / 2 : -width / 2, -width / 2) * matrix;
                if (icon.IsFilled)
                {
                    recorder.Fill(icon.Shape, paint, matrix);
                }
                else
                {
                    recorder.Stroke(icon.Shape, new Stroke(icon.LineWidth) { Cap = LineCap.Round, Join = LineJoin.Round }, paint, matrix);
                }

                break;
        }
    }

    /// <summary>Lets both sides of an upright bar stand between two pixels, so that several of them look the same.</summary>
    private static RectF64 Sharpen(RectF64 bar, in Matrix3x2F64 matrix, double pixels)
    {
        var scale = Math.Abs(matrix.M11) * pixels;
        var width = Math.Max(1, Math.Round(bar.Width * scale));
        var left = Math.Round((matrix.M31 * pixels) - (width / 2));
        var middle = (left + (width / 2) - (matrix.M31 * pixels)) / (matrix.M11 * pixels);
        return new RectF64(middle - (width / scale / 2), bar.Top, middle + (width / scale / 2), bar.Bottom);
    }

    private static void AddWave(PathBuilder path, double length, double height, double count, double now)
    {
        var pieces = (int)Math.Ceiling(Math.Max(1, count) * PiecesOfWave);
        var last = GetPoint(0);
        path.MoveTo(last);
        for (var i = 1; i <= pieces; i++)
        {
            // Each point pulls the curve, which goes through the middles between them.
            var point = GetPoint((double)i / pieces);
            var middle = new PointF64((last.X + point.X) / 2, (last.Y + point.Y) / 2);
            _ = i == 1 ? path.LineTo(middle) : path.QuadraticTo(last, middle);
            last = point;
        }

        path.LineTo(last);

        PointF64 GetPoint(double part)
        {
            var swell = Math.Sin(Math.PI * part);
            return new PointF64((part - .5) * length, height / 2 * swell * swell * Math.Sin(Math.Tau * ((count * part) - now)));
        }
    }
}

/// <summary>The gradients of the marks of a picture that have a tail, for one color. The UI thread makes it, and nobody changes it.</summary>
internal sealed class LoopTails
{
    // A picture is seldom there in more colors at the same time.
    private const int Kept = 16;

    private LoopTails(LoopPicture picture, Color color, double contrast, LoopTails? next)
    {
        (Color, Contrast, Next) = (color, contrast, next);
        Paints = new SweepGradient?[picture.Marks.Length];
        for (var i = 0; i < Paints.Length; i++)
        {
            if (picture.Marks[i] is { Shape: LoopShape.Tail } mark)
            {
                // In front of the head it is clear again at once. Otherwise the smooth edge of the start would have a pixel of the head.
                var length = mark.Height.GetValue(0);
                Paints[i] = new SweepGradient(default, -Math.PI / 2,
                    [new(0, color.WithAlpha(0)), new(length * .25, Fade(.25)), new(length * .5, Fade(.5)), new(length * .75, Fade(.75)), new(length, color), new(length + ((1 - length) / 2), color), new(length + ((1 - length) / 2), color.WithAlpha(0))]);
            }
        }

        Color Fade(double part) => color.WithAlpha(color.A * LoopPainter.GetAlpha(part, contrast));
    }

    public SweepGradient?[] Paints { get; }

    private Color Color { get; }

    private double Contrast { get; }

    private LoopTails? Next { get; }

    /// <summary>Gets the ones for a color. Only a color that is new makes some.</summary>
    /// <returns>The gradients, or <see langword="null"/> for a picture without a tail.</returns>
    public static LoopTails? Get(LoopPicture picture, Color color, double contrast)
    {
        if (!picture.HasTail)
        {
            return null;
        }

        var count = 0;
        for (var tails = picture.Tails; tails is not null; tails = tails.Next)
        {
            if (tails.Color == color && tails.Contrast == contrast)
            {
                return tails;
            }

            count++;
        }

        // Another application in this process can do the same now. Then one of both is made again later.
        return picture.Tails = new LoopTails(picture, color, contrast, count < Kept ? picture.Tails : null);
    }
}
