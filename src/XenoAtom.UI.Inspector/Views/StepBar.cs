// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>When a step of a frame has run, as a bar in the time of the whole frame.</summary>
internal sealed partial class StepBar : Visual
{
    public StepBar() => HorizontalAlignment = HorizontalAlignment.Stretch;

    /// <summary>Gets or sets where the bar begins and ends, from 0 to 1, or <see langword="null"/> when nobody knows.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial (double Start, double End)? Part { get; set; }

    [Bindable(Kind = PropertyKind.Picture)]
    public partial ThemeColor Color { get; set; }

    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(60, 12)) { GrowX = 1, ShrinkX = 1 };

    protected override void OnRender(DrawContext context)
    {
        var bounds = context.Bounds;
        context.Fill(bounds, 3, ThemeColor.Well);
        if (Part is { } part)
        {
            var start = Math.Clamp(part.Start, 0, 1) * bounds.Width;
            var end = Math.Clamp(part.End, 0, 1) * bounds.Width;
            context.Fill(new RectF64(Math.Min(start, bounds.Width - 2), 0, Math.Max(end, start + 2), bounds.Height), end - start >= 6 ? 3 : 0, Color);
        }
    }
}
