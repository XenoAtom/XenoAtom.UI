// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Stations;

/// <summary>Draws the values of a station as bars, which are paler near the edges of the list.</summary>
internal sealed class Trace(Station station, ScrollViewer list) : Visual
{
    private const int Bars = 100;
    private const double RowHeight = 28;

    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(Bars * 2, 24));

    protected override void OnRender(DrawContext context)
    {
        var place = (station.Number * RowHeight) - list.Offset.Y;
        var isPale = place < RowHeight || place > list.Viewport.Height - (2 * RowHeight);
        for (var i = 0; i < Bars; i++)
        {
            var height = 2 + (20 * Smooth(i * station.Values.Length / Bars));
            context.Fill(RectF64.FromSize(i * 2, 24 - height, 1, height), isPale ? ThemeColor.Line : ThemeColor.Accent);
        }
    }

    /// <summary>Gets a value between 0 and 1 from the values around it, the near ones first.</summary>
    private double Smooth(int index)
    {
        var (sum, weights) = (0d, 0d);
        for (var i = 0; i < station.Values.Length; i++)
        {
            var weight = Math.Exp(-(i - index) * (i - index) / 50d);
            sum += station.Values[i] * weight;
            weights += weight;
        }

        return Math.Clamp(.5 + (sum / weights / 3), 0, 1);
    }
}
