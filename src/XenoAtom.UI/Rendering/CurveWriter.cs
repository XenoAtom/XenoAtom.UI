// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Rendering;

/// <summary>Writes a curve that goes to the right. When it has many corners in one pixel, only the first, the lowest, the highest and the last one of them count, so no peak is lost.</summary>
/// <param name="path">Gets the curve.</param>
/// <param name="column">The width of a pixel.</param>
/// <param name="ground">Where the ground is, to write the area between it and the curve, or <see cref="double.NaN"/> for the curve alone.</param>
internal ref struct CurveWriter(PathBuilder path, double column, double ground)
{
    private double _end = double.NegativeInfinity;
    private PointF64 _low;
    private PointF64 _high;
    private PointF64 _last;
    private int _count;
    private bool _isOpen;

    /// <summary>Adds a corner.</summary>
    /// <param name="point">Its place, not to the left of the one before.</param>
    /// <param name="isStart">Whether no line goes to it.</param>
    public void Add(PointF64 point, bool isStart)
    {
        if (isStart || !_isOpen)
        {
            End();
            _isOpen = true;
            if (double.IsNaN(ground))
            {
                path.MoveTo(point);
            }
            else
            {
                path.MoveTo(new PointF64(point.X, ground)).LineTo(point);
            }

            Begin(point);
        }
        else if (point.X >= _end)
        {
            WriteColumn();
            path.LineTo(point);
            Begin(point);
        }
        else
        {
            _low = point.Y > _low.Y ? point : _low;
            _high = point.Y < _high.Y ? point : _high;
            (_last, _count) = (point, _count + 1);
        }
    }

    /// <summary>Ends the line. The next corner begins another one.</summary>
    public void End()
    {
        if (!_isOpen)
        {
            return;
        }

        WriteColumn();
        if (!double.IsNaN(ground))
        {
            path.LineTo(new PointF64(_last.X, ground)).Close();
        }

        _isOpen = false;
    }

    private void Begin(PointF64 point) => (_end, _low, _high, _last, _count) = (point.X + column, point, point, point, 0);

    private void WriteColumn()
    {
        if (_count > 1)
        {
            var (first, second) = _low.X <= _high.X ? (_low, _high) : (_high, _low);
            path.LineTo(first).LineTo(second);
        }

        if (_count > 0)
        {
            path.LineTo(_last);
        }

        _count = 0;
    }
}
