// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Rendering;

/// <summary>The lines of a <see cref="LineChart"/> as paths, the same in each skin.</summary>
internal sealed class LineShape
{
    private readonly PathBuilder _path = new();
    private LinearGradient? _ground;
    private (Color Color, double Opacity, double Top, double Bottom) _groundKey;

    /// <summary>Writes the line of a series, with all that a pixel can show.</summary>
    /// <param name="chart">The chart.</param>
    /// <param name="series">The number of the series.</param>
    /// <param name="ground">Where the ground is, for the area between it and the line, or <see cref="double.NaN"/> for the line alone.</param>
    /// <returns>The path. It is another one after the next call.</returns>
    public PathBuilder Write(LineChart chart, int series, double ground)
    {
        var frame = chart.Frame;
        _path.Clear();
        var corners = new PooledBuffer<ChartPoint>();
        try
        {
            var column = chart.GetResolution() / chart.SystemWindow!.Scale;
            var count = chart.Series[series].Data.Reduce(frame.GetVisible(series, hasNeighbors: true), column, ref corners);
            var (isOpen, last) = (false, default(PointF64));
            foreach (var corner in corners.Span[..count])
            {
                if (double.IsNaN(corner.Y))
                {
                    End(ref isOpen, last, ground);
                    continue;
                }

                var point = new PointF64(frame.GetX(corner.X), frame.GetY(corner.Y));
                if (isOpen)
                {
                    _path.LineTo(point);
                }
                else if (double.IsNaN(ground))
                {
                    _path.MoveTo(point);
                }
                else
                {
                    _path.MoveTo(new PointF64(point.X, ground)).LineTo(point);
                }

                (isOpen, last) = (true, point);
            }

            End(ref isOpen, last, ground);
        }
        finally
        {
            corners.Dispose();
        }

        return _path;
    }

    /// <summary>Gets the color of the area below a line, which goes away towards the ground.</summary>
    public LinearGradient GetGround(Color color, double opacity, double top, double bottom)
    {
        if (_ground is null || _groundKey != (color, opacity, top, bottom))
        {
            _groundKey = (color, opacity, top, bottom);
            _ground = new LinearGradient(new PointF64(0, top), new PointF64(0, bottom), color.WithAlpha(color.A * opacity), color.WithAlpha(color.A * opacity * .1));
        }

        return _ground;
    }

    private void End(ref bool isOpen, PointF64 last, double ground)
    {
        if (isOpen && !double.IsNaN(ground))
        {
            _path.LineTo(new PointF64(last.X, ground)).Close();
        }

        isOpen = false;
    }
}

/// <summary>The lines of a chart, one for each series, which a renderer keeps.</summary>
internal sealed class LineShapes
{
    private readonly List<LineShape> _shapes = [];

    public LineShape this[int index]
    {
        get
        {
            while (_shapes.Count <= index)
            {
                _shapes.Add(new LineShape());
            }

            return _shapes[index];
        }
    }
}
