// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Mcp.Agents;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>
/// The frames of a window as blocks in four rows: the UI thread, the window thread, the GPU and the display. A fifth one has what the agents did meanwhile. Drag or turn the wheel to go to another time, and
/// turn it with Ctrl to see more or less of it. Long rests are left out.
/// </summary>
/// <remarks>It draws only the frames that can be seen. The same frames are rows of a grid, for the keyboard and for screen readers.</remarks>
internal sealed partial class TimeLine : Visual
{
    public const double RowHeight = 26;
    private const int FrameRows = 4;

    private const double BlockHeight = 16;

    // Pixels for a microsecond. The smallest one still has more than a pixel for a frame.
    private const double SmallestScale = .0001;
    private const double LargestScale = 1;
    private const double Step = 1.25;
    private const double WheelStep = 60;

    // Room behind the newest frame, in units.
    private const double End = 24;

    private double _dragged;

    public TimeLine()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch;
        Name = "Time line";
    }

    /// <summary>Gets or sets the frames.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial FrameHistory? Frames { get; set; }

    /// <summary>Gets or sets the key of the selected frame.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial long? SelectedFrame { get; set; }

    /// <summary>Gets or sets what the agents have done.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial AgentLog? Agents { get; set; }

    /// <summary>Gets or sets whether there is a row for the agents.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial bool HasAgents { get; set; }

    /// <summary>Gets or sets the time at the right side, without rests, or <see langword="null"/> while the newest frame is there. Each window of an app has its own.</summary>
    public double? LastTime
    {
        get => Frames?.LastTime;
        set => Bind.Frames.Peek()?.LastTime = value;
    }

    /// <summary>Gets or sets the units for a microsecond.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double Scale { get; set; } = .004;

    /// <summary>Called when somebody has clicked a frame.</summary>
    public event Action<long>? Clicked;

    protected internal override bool IsPointerTarget => true;

    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.Image;

    /// <summary>Gets the time at the right side as it is now.</summary>
    public double? GetLastTime() => PeekLastTime() ?? (Bind.Frames.Peek() is { Frames.Count: > 0 } frames ? GetNewest(frames, Bind.Scale.Peek()) : null);

    /// <summary>Shows more or less time.</summary>
    /// <param name="factor">More than one for a closer look.</param>
    /// <param name="x">The place that stays where it is.</param>
    public void Zoom(double factor, double x)
    {
        if (Bind.Frames.Peek() is not { } frames || frames.Frames.Count == 0)
        {
            return;
        }

        var before = Bind.Scale.Peek();
        var scale = Math.Clamp(before * factor, SmallestScale, LargestScale);
        var room = Size.Width - x;
        if (PeekLastTime() is { } right)
        {
            LastTime = Limit(frames, right - (room / before) + (room / scale), scale);
        }

        Scale = scale;
    }

    /// <summary>Brings a frame into view.</summary>
    public void Reveal(long key)
    {
        if (Bind.Frames.Peek() is not { } frames || frames.IndexOf(key) is not (>= 0 and var index))
        {
            return;
        }

        var (scale, width) = (Bind.Scale.Peek(), Size.Width);
        var right = PeekLastTime() ?? GetNewest(frames, scale);
        var (start, end) = (frames.GetPlace(index, frames.Frames[index].Start), frames.GetPlace(index, frames.Frames[index].End));
        if (start < right - (width / scale) || end > right)
        {
            LastTime = Limit(frames, ((start + end) / 2.0) + (width / scale / 2), scale);
        }
        else
        {
            // It stays where it is, also when new frames come.
            LastTime = right;
        }
    }

    /// <summary>Puts a frame into the middle.</summary>
    public void Center(long key)
    {
        if (Bind.Frames.Peek() is { } frames && frames.IndexOf(key) is >= 0 and var index)
        {
            LastTime = Limit(frames, ((frames.GetPlace(index, frames.Frames[index].Start) + frames.GetPlace(index, frames.Frames[index].End)) / 2.0) + (Size.Width / Bind.Scale.Peek() / 2), Bind.Scale.Peek());
        }
    }

    /// <summary>Gets the indices of the first and of the last frame that can be seen.</summary>
    public (int First, int Last) GetShown(FrameHistory frames)
    {
        var right = LastTime ?? GetNewest(frames, Scale);
        var last = frames.Frames.Count - 1;
        var first = Math.Min(last, frames.FindFirst(right - (Size.Width / Scale)));
        return (first, Math.Clamp(frames.FindFirst(right), first, last));
    }

    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(300, RowHeight * (HasAgents ? FrameRows + 1 : FrameRows) * context.Sizes.TextScale)) { GrowX = 1, ShrinkX = 1 };

    protected override void OnRender(DrawContext context)
    {
        if (Frames is not { Version: >= 0, Frames.Count: > 0 } frames)
        {
            return;
        }

        var (scale, bounds) = (Scale, context.Bounds);
        var rows = HasAgents ? FrameRows + 1 : FrameRows;
        var row = bounds.Height / rows;
        var right = LastTime ?? GetNewest(frames, scale);
        var left = right - (bounds.Width / scale);
        for (var line = 0; line < rows; line++)
        {
            context.Fill(new RectF64(0, (line * row) + 1, bounds.Width, ((line + 1) * row) - 1), 4, ThemeColor.Well);
        }

        var works = HasAgents ? Agents?.Work : null;
        var firstWork = 0;
        using var clip = context.Clipping(bounds);
        for (var i = frames.FindFirst(left); i < frames.Frames.Count; i++)
        {
            var frame = frames.Frames[i];
            var (start, end) = (GetX(frame.Start), GetX(frame.End));
            if ((frames.GetFirstStart(i) - left) * scale > bounds.Width)
            {
                // Neither this one nor one after it begins before the right side.
                break;
            }

            if (frames.IsAfterRest(i))
            {
                // Nothing has happened here for longer than the picture says.
                context.Fill(new RectF64(start - 4, 0, start - 3, bounds.Height), ThemeColor.Line);
                context.Fill(new RectF64(start - 7, 0, start - 6, bounds.Height), ThemeColor.Line);
            }

            if (frame.IsLate)
            {
                // A line at the top is there for whoever does not see the color.
                context.Fill(new RectF64(start, 0, Math.Max(end, start + 2), bounds.Height), Tinted.Get(context, ThemeColor.Fault, .28));
                context.Fill(new RectF64(start, 0, Math.Max(end, start + 2), 2), ThemeColor.Fault);
            }

            if (frame.Key == SelectedFrame)
            {
                // Beside the blocks and not over them, so that the color of a late frame stays.
                var (a, b) = (start - 4, Math.Max(end, start + 1) + 4);
                context.Fill(new RectF64(a, 0, b, bounds.Height), ThemeColor.Hover);
                context.Fill(new RectF64(a, 0, a + 2, bounds.Height), ThemeColor.Accent);
                context.Fill(new RectF64(b - 2, 0, b, bounds.Height), ThemeColor.Accent);
            }

            if (frame.Work is { } work)
            {
                var update = work.End - work.Update;
                if (work is { Input: not null, Handlers: > 0 })
                {
                    Block(context, 0, work.HandlerStart, work.HandlerStart + work.Handlers, FrameSteps.Handlers);
                }

                // The steps can take turns when the layout runs again. So each block has the time of all its turns.
                Block(context, 0, update, work.End, FrameSteps.Other);
                var place = update;
                Part(context, work.Measure, FrameSteps.Measure);
                Part(context, work.Arrange, FrameSteps.Arrange);
                Part(context, work.Record, FrameSteps.Record);

                void Part(scoped in DrawContext target, long time, ThemeColor color)
                {
                    if (time * scale >= .5)
                    {
                        Block(target, 0, place, place + time, color);
                    }

                    place += time;
                }
            }

            Block(context, 1, frame.DrawStart, frame.DrawStart + frame.Frame.Draw, FrameSteps.Draw);
            Block(context, 1, frame.DrawStart + frame.Frame.Draw, frame.Frame.End, FrameSteps.Present);
            if (frame.GpuTime is { } gpu)
            {
                Block(context, 2, frame.Frame.End, frame.Frame.End + gpu, FrameSteps.Gpu);
            }

            if (frame.ShownTime is { } shown)
            {
                var x = GetX(shown);
                context.Fill(new RectF64(x - 1, (3 * row) + ((row - BlockHeight) / 2), x + 1, (3 * row) + ((row + BlockHeight) / 2)), FrameSteps.Shown);
            }

            // Between two frames the time belongs to the later one, unless there was a rest that the picture leaves out.
            var first = i == 0 || frames.IsAfterRest(i) ? frame.Start : Math.Min(frame.Start, frames.Frames[i - 1].End);
            for (; firstWork < works?.Count && works[firstWork].Step.End < first; firstWork++)
            {
                // It was over before this frame, and so before the next ones.
            }

            for (var j = firstWork; j < works?.Count && works[j].Step.Start <= frame.End; j++)
            {
                var (agent, step) = works[j];
                var (from, to) = (Math.Max(step.Start, first), Math.Min(step.End ?? long.MaxValue, frame.End));
                if (from <= to && step.Window == frames.Window)
                {
                    var color = AgentLog.GetColor(agent);
                    // Whole units, so that the parts of a long one have no seam between them.
                    var place = new RectF64(Math.Floor(GetX(from)), (FrameRows * row) + ((row - BlockHeight) / 2), Math.Ceiling(Math.Max(GetX(to), GetX(from) + 2)), (FrameRows * row) + ((row + BlockHeight) / 2));
                    context.Fill(place, AgentPainter.GetRim(color));
                    context.Fill(new RectF64(place.Left, place.Top + 1, place.Right, place.Bottom - 1), AgentNames.GetColor(color));
                }
            }

            double GetX(long time) => (frames.GetPlace(i, time) - left) * scale;

            void Block(scoped in DrawContext target, int line, long from, long to, ThemeColor color)
            {
                var (a, b) = (GetX(from), GetX(to));
                var place = new RectF64(a, (line * row) + ((row - BlockHeight) / 2), Math.Max(b, a + 1), (line * row) + ((row + BlockHeight) / 2));
                target.Fill(place, place.Width >= 6 ? 2 : 0, color);
            }
        }
    }

    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (e.Button == PointerButton.Left)
        {
            _dragged = e.GetPosition(this).X;
            e.IsHandled = true;
        }
    }

    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (e.IsDragging && (e.HeldButtons & PointerButtons.Left) != 0)
        {
            var x = e.GetPosition(this).X;
            Move(_dragged - x);
            _dragged = x;
            e.IsHandled = true;
        }
    }

    protected internal override void OnPointerScrolled(ref PointerEvent e)
    {
        var delta = Math.Abs(e.Scroll.X) > Math.Abs(e.Scroll.Y) ? e.Scroll.X : e.Scroll.Y;
        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.System)) != 0)
        {
            Zoom(Math.Pow(Step, -delta), e.GetPosition(this).X);
        }
        else
        {
            Move(delta * WheelStep);
        }

        e.IsHandled = true;
    }

    protected internal override void OnPointerClicked(ref PointerEvent e)
    {
        if (e.Button != PointerButton.Left || Bind.Frames.Peek() is not { Frames.Count: > 0 } frames)
        {
            return;
        }

        // The nearest one, because a frame can be a pixel wide.
        var scale = Bind.Scale.Peek();
        var place = (PeekLastTime() ?? GetNewest(frames, scale)) - ((Size.Width - e.GetPosition(this).X) / scale);
        var (nearest, distance) = (-1, 12 / scale);
        for (var i = frames.FindFirst(place - distance); i < frames.Frames.Count; i++)
        {
            var frame = frames.Frames[i];
            var (start, end) = (frames.GetPlace(i, frame.Start), frames.GetPlace(i, frame.End));
            if (frames.GetFirstStart(i) > place + distance)
            {
                break;
            }

            // In two frames that overlap, the later one is the one whose work begins here.
            var next = Math.Max(0, Math.Max(start - place, place - end));
            if (next <= distance)
            {
                (nearest, distance) = (i, next);
            }
        }

        if (nearest >= 0)
        {
            Clicked?.Invoke(frames.Frames[nearest].Key);
        }

        e.IsHandled = true;
    }

    /// <summary>Goes to a later time, or to an earlier one.</summary>
    private void Move(double units)
    {
        if (units != 0 && Bind.Frames.Peek() is { Frames.Count: > 0 } frames)
        {
            var scale = Bind.Scale.Peek();
            var newest = GetNewest(frames, scale);
            var next = (PeekLastTime() ?? newest) + (units / scale);

            // At the end it follows the newest frame again.
            LastTime = next >= newest ? null : Limit(frames, next, scale);
        }
    }

    private static double GetNewest(FrameHistory frames, double scale) => frames.LastEnd + (End / scale);

    /// <summary>Keeps the oldest frame or the newest one in view.</summary>
    private double Limit(FrameHistory frames, double right, double scale)
    {
        // The first frame can be the last one on the display.
        var newest = GetNewest(frames, scale);
        var oldest = Math.Min(newest, frames.GetPlace(0, frames.Frames[0].Start) + Math.Min(Size.Width / 2 / scale, frames.Frames[0].End - frames.Frames[0].Start));
        return Math.Clamp(right, oldest, newest);
    }

    private double? PeekLastTime()
    {
        using var untracked = Run.Untracked();
        return LastTime;
    }
}
