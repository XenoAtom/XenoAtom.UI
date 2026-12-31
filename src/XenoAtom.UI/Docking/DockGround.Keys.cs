// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Docking;

internal partial class DockGround
{
    // From the edge of the area to the place that means it.
    private const double AtEdge = 2;

    /// <summary>Finds the nearest other place on a way.</summary>
    public (PointF64 Point, DockPlace? Place)? FindStep(DockDrag drag, SizeF64 way)
    {
        var (best, least) = (default((PointF64, DockPlace?)?), double.PositiveInfinity);
        foreach (var (group, bounds) in _base.Groups)
        {
            var content = new RectF64(bounds.Left, bounds.Top + drag.TabSize.Height, bounds.Right, bounds.Bottom);
            Try(content.Center);
            if (CanJoin(drag, group))
            {
                TrySides(content, Math.Min(content.Width, content.Height) * SidePart / 2);
            }
        }

        TrySides(drag.Pane.IsDocument ? _base.Documents : _area, AtEdge);
        return best;

        void TrySides(RectF64 area, double inset)
        {
            Try(new PointF64(area.Left + inset, area.Center.Y));
            Try(new PointF64(area.Right - inset, area.Center.Y));
            Try(new PointF64(area.Center.X, area.Top + inset));
            Try(new PointF64(area.Center.X, area.Bottom - inset));
        }

        void Try(PointF64 point)
        {
            var (x, y) = (point.X - drag.Point.X, point.Y - drag.Point.Y);
            var (along, across) = way.Width != 0 ? (x * way.Width, Math.Abs(y)) : (y * way.Height, Math.Abs(x));
            var distance = along + (2 * across);
            if (along > 1 && distance < least && Hit(drag, point) is var next && next != drag.Wanted && (next is null || _view.IsRight(drag, next.Value)))
            {
                (best, least) = ((point, next), distance);
            }
        }
    }

    public PointF64 GetPlaceInWindow(PointF64 point)
    {
        var origin = GetPositionInWindow();
        return new PointF64(origin.X + (IsRightToLeft ? _size.Width - point.X : point.X), origin.Y + point.Y);
    }
}
