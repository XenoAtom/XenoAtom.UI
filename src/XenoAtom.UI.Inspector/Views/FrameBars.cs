// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>All frames as bars, as high as their work: the UI thread below, the drawing above it. The line is the time that the display gives to a frame. A press or a drag goes there.</summary>
internal sealed partial class FrameBars : Visual
{
    private const double SmallestBar = 4;
    private const double LargestBar = 12;

    // The line of the display is at this part of the height. A late frame can take ten times as long, so what is above the rest is cut.
    private const double LineShare = .66;

    private readonly TimeLine _line;

    /// <param name="line">The time line that shows a part of them.</param>
    public FrameBars(TimeLine line)
    {
        _line = line;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        Name = "All frames";
    }

    /// <summary>Gets or sets the frames.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial FrameHistory? Frames { get; set; }

    protected internal override bool IsPointerTarget => true;

    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.Image;

    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(200, 60 * context.Sizes.TextScale)) { GrowX = 1, ShrinkX = 1 };

    protected override void OnRender(DrawContext context)
    {
        var bounds = context.Bounds;
        context.Fill(bounds, 5, ThemeColor.Well);
        if (Frames is not { Version: >= 0, Frames.Count: > 0 and var count } frames)
        {
            return;
        }

        var (bars, width) = GetBars(count, bounds.Width);
        var budget = bounds.Height * LineShare;
        var (first, last) = _line.GetShown(frames);
        context.Fill(new RectF64(GetBar(first) * width, 0, (GetBar(last) + 1) * width, bounds.Height), 5, ThemeColor.Hover);
        for (var bar = 0; bar < bars; bar++)
        {
            // More frames than bars: the worst one of them counts, because this is what somebody looks for.
            FrameRecord? worst = null;
            for (var i = (int)((long)bar * count / bars); i < (int)((long)(bar + 1) * count / bars); i++)
            {
                worst = worst is null || GetCost(frames.Frames[i]) > GetCost(worst) ? frames.Frames[i] : worst;
            }

            if (worst is null)
            {
                continue;
            }

            var unit = budget / (worst.Frame.Interval > 0 ? worst.Frame.Interval : 16_667);
            var ui = Math.Min(bounds.Height, (worst.UITime ?? 0) * unit);
            var all = Math.Clamp(GetCost(worst) * unit, 1, bounds.Height);
            var (left, right) = ((bar * width) + .5, ((bar + 1) * width) - .5);
            context.Fill(new RectF64(left, bounds.Height - all, right, bounds.Height - ui), worst.IsLate ? ThemeColor.Fault : FrameSteps.Draw);
            context.Fill(new RectF64(left, bounds.Height - ui, right, bounds.Height), FrameSteps.Measure);
            if (GetCost(worst) * unit > bounds.Height)
            {
                // The gap says that the bar goes on.
                context.Fill(new RectF64(left, 4, right, 6), ThemeColor.Well);
            }
        }

        context.Fill(new RectF64(0, bounds.Height - budget, bounds.Width, bounds.Height - budget + 1), ThemeColor.LineStrong);

        int GetBar(int frame) => (int)((long)frame * bars / count);
    }

    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (e.Button == PointerButton.Left)
        {
            Go(e.GetPosition(this).X);
            e.IsHandled = true;
        }
    }

    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (e.IsDragging && (e.HeldButtons & PointerButtons.Left) != 0)
        {
            Go(e.GetPosition(this).X);
            e.IsHandled = true;
        }
    }

    private static long GetCost(FrameRecord frame) => (frame.UITime ?? 0) + Math.Max(frame.Frame.Draw + frame.Frame.Present, frame.GpuTime ?? 0);

    private static (int Count, double Width) GetBars(int frames, double room)
    {
        var bars = Math.Clamp((int)(room / SmallestBar), 1, frames);
        return (bars, Math.Min(LargestBar, room / bars));
    }

    private void Go(double x)
    {
        if (Bind.Frames.Peek() is { Frames.Count: > 0 and var count } frames)
        {
            var (bars, width) = GetBars(count, Size.Width);
            _line.Center(frames.Frames[(int)((long)Math.Clamp((int)(x / width), 0, bars - 1) * count / bars)].Key);
        }
    }
}
