// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Rendering;

/// <summary>Where a canvas shows its plane: a zoom, and the place of its zero in the canvas, on a whole pixel. So lines on whole units are sharp without a zoom.</summary>
/// <param name="Zoom">The units of the window in one unit of the plane.</param>
/// <param name="Left">The place of the zero from the left.</param>
/// <param name="Top">The place of the zero from above.</param>
internal readonly record struct CanvasView(double Zoom, double Left, double Top)
{
    /// <summary>Gets the point of the plane at a place in the canvas.</summary>
    public PointF64 ToPlane(PointF64 place) => new((place.X - Left) / Zoom, (place.Y - Top) / Zoom);

    /// <summary>Gets the place of a point of the plane in the canvas.</summary>
    public PointF64 ToView(PointF64 point) => new((point.X * Zoom) + Left, (point.Y * Zoom) + Top);

    /// <summary>Gets the place of a part of the plane in the canvas.</summary>
    public RectF64 ToView(RectF64 area) => new((area.Left * Zoom) + Left, (area.Top * Zoom) + Top, (area.Right * Zoom) + Left, (area.Bottom * Zoom) + Top);

    /// <summary>Gets the part of the plane at a place in the canvas.</summary>
    public RectF64 ToPlane(RectF64 place) => new(ToPlane(place.TopLeft), ToPlane(new PointF64(place.Right, place.Bottom)));
}
