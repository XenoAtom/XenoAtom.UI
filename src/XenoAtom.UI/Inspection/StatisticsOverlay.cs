// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Inspection;

/// <summary>Shows what the frames of a window cost, above everything in it.</summary>
/// <remarks>
/// It changes at most four times a second while the app makes scenes or the window shows frames, and once more when there were none since. After this
/// nothing runs: the next frame wakes it.
/// </remarks>
internal sealed class StatisticsOverlay : SceneOverlay
{
    /// <summary>The shortest time between two pictures.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(250);

    // The time that the numbers are about.
    private static readonly TimeSpan s_span = TimeSpan.FromSeconds(2);

    private const double Distance = 8;
    private const double Padding = 8;
    private const double LineHeight = 14;
    private const double LabelWidth = 46;
    private const double BarsHeight = 22;
    private const double BarWidth = 3;
    private const double BarStep = 4;

    private readonly Window _window;
    private readonly Application _application;
    private readonly FrameLog _log;
    private readonly IDisposable _listening;
    private readonly ITimer _timer;
    private readonly TimeSpan[] _times = new TimeSpan[80];
    private Segment? _segment;

    // The frame around the visual under the pointer. Its places are those of the window.
    private Segment? _mark;
    private OverlayContent _content;
    private SizeF64 _size;
    private bool _isWaiting;
    private bool _hasNewScene;
    private bool _isAtRest = true;
    private long _frameCount;
    private volatile bool _isDisposed;

    public StatisticsOverlay(Window window, FrameLog log, OverlayContent content)
    {
        _content = content;
        _window = window;
        _application = window.Application!;
        _log = log;
        _listening = log.ListenTo(window);
        _timer = _application.TimeProvider.CreateTimer(static overlay => ((StatisticsOverlay)overlay!).OnTimer(), this, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        if (window.SceneNumber > 0)
        {
            Refresh();
        }
    }

    /// <summary>Gets or sets what it shows. Another content comes at once.</summary>
    public OverlayContent Content
    {
        get => _content;
        set
        {
            if (value != _content)
            {
                _content = value;
                Refresh();
                if (_isWaiting)
                {
                    // The next picture was due soon. It waits its time again.
                    _timer.Change(Interval, Timeout.InfiniteTimeSpan);
                }
            }
        }
    }

    public override void OnPointerMoved()
    {
        if (_content == OverlayContent.StatisticsAndVisual)
        {
            Wait();
        }
    }

    public override void AddTo(Scene scene)
    {
        if (_mark is { } mark)
        {
            scene.Add(mark, default);
        }

        // An app has the least at the lower right.
        if (_segment is { } segment)
        {
            var (window, size) = (_window.Size, _size);
            scene.Add(segment, new PointF64(Math.Max(0, Math.Floor(window.Width - size.Width - Distance)), Math.Max(0, Math.Floor(window.Height - size.Height - Distance))));
        }
    }

    public override void OnSceneMade()
    {
        _hasNewScene = true;
        if (_segment is null)
        {
            // The window has its size now.
            Refresh();
        }

        Wait();
    }

    public override void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            _timer.Dispose();
            _listening.Dispose();
            _segment?.Release();
            _mark?.Release();
            (_segment, _mark) = (null, null);
        }
    }

    private void Wait()
    {
        if (!_isWaiting)
        {
            _isWaiting = true;
            _timer.Change(Interval, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>Called on a thread of the clock.</summary>
    private void OnTimer()
    {
        try
        {
            _application.Loop.Post(static overlay => overlay.OnTime(), this);
        }
        catch (Exception) when (_isDisposed || _application.Loop.IsDone)
        {
            // The application has ended in this moment, and its window system with it.
        }
    }

    private void OnTime()
    {
        if (_isDisposed)
        {
            return;
        }

        _isWaiting = false;
        var count = _log.GetFrameCount(_window);
        _isAtRest = !_hasNewScene && count == _frameCount;
        (_hasNewScene, _frameCount) = (false, count);
        Refresh();
        if (!_isAtRest)
        {
            Wait();
        }
        else if (_window.Frames is { } frames)
        {
            // A frame can still come without a scene: one that had to wait for the display, or one of something that moves.
            frames.FrameCame = OnFrameCame;
            if (_log.GetFrameCount(_window) != count)
            {
                Wait();
            }
        }
    }

    /// <summary>Called on the window thread.</summary>
    private void OnFrameCame()
    {
        try
        {
            _application.Loop.Post(static overlay => overlay.OnFrame(), this);
        }
        catch (Exception) when (_isDisposed || _application.Loop.IsDone)
        {
            // As with the clock.
        }
    }

    private void OnFrame()
    {
        if (!_isDisposed)
        {
            Wait();
        }
    }

    private void Refresh()
    {
        var (segment, mark) = (_window.Segments.Rent(), (Segment?)null);
        try
        {
            var visual = default(MarkedVisual?);
            try
            {
                visual = _content == OverlayContent.StatisticsAndVisual && _window.PointerPosition is { } position ? Describe(position) : null;
            }
            catch (Exception exception)
            {
                // Code of a visual, and the app must not end because of a tool.
                visual = new MarkedVisual { Name = $"failed, {exception.GetType().Name}" };
            }

            if (visual is { HasPlace: true } marked)
            {
                mark = _window.Segments.Rent();
                DrawMark(mark.Recorder, marked, _window.Scope!.Theme);
            }

            Draw(segment.Recorder, visual);
        }
        catch
        {
            segment.Release();
            mark?.Release();
            throw;
        }

        // The scenes that show the old picture still use it.
        _segment?.Release();
        _mark?.Release();
        (_segment, _mark) = (segment, mark);
        Version++;
        _window.InvalidateOverlay();
    }

    /// <summary>Asks the visual at a place all that the panel shows of it.</summary>
    private MarkedVisual? Describe(PointF64 position)
    {
        if (FindVisual(position) is not { } visual)
        {
            return null;
        }

        // Layout has put both on whole pixels, and the margin belongs to the visual around.
        var scale = _window.Scale;
        var padding = GetPadding(visual);
        var id = visual.Id is { } name ? $" #{name.ReplaceLineEndings(" ")}" : "";
        return new MarkedVisual
        {
            Name = $"[{visual.GetNodeRef()}] {SnapshotBuilder.GetTypeName(visual)}{id}",
            HasPlace = true,
            Bounds = SnapshotBuilder.GetBounds(visual),
            Margin = visual.Margin,
            Padding = padding,
            LaidOutMargin = GetLaidOut(visual.Margin, visual.Parent is { IsRightToLeft: true }),
            LaidOutPadding = GetLaidOut(padding, visual.IsRightToLeft),
        };

        InsetsF64 GetLaidOut(InsetsF64 insets, bool isRightToLeft)
        {
            insets = Visual.Round(insets, scale);
            return isRightToLeft ? new InsetsF64(insets.Right, insets.Top, insets.Left, insets.Bottom) : insets;
        }
    }

    /// <summary>Finds the innermost visual at a place, also one that takes no pointer. Of a secret it finds nothing that is in it.</summary>
    private Visual? FindVisual(PointF64 position)
    {
        Visual? found = null;
        for (var i = _window.Layers.Count - 1; i >= 0 && found is null; i--)
        {
            // A layer is as large as the window. What counts is in it, unless nothing behind it can be used.
            found = Find(_window.Layers[i]) is { } inLayer and not Layer { IsModal: false } ? inLayer : null;
        }

        found ??= Find(_window);
        return found is null ? null : SnapshotBuilder.FindSecret(found) ?? found;

        Visual? Find(Visual visual)
        {
            var isInside = SnapshotBuilder.GetBounds(visual).Contains(position);
            if (!visual.IsVisible || (visual.ClipToBounds && !isInside))
            {
                return null;
            }

            var children = visual.UntrackedChildren;
            for (var i = children.Length - 1; i >= 0; i--)
            {
                if (Find(children[i]) is { } inChild)
                {
                    return inChild;
                }
            }

            return isInside ? visual : null;
        }
    }

    /// <summary>Gets the padding of a visual, whatever its type is.</summary>
    private static InsetsF64 GetPadding(Visual visual)
    {
        var reader = new PaddingReader();
        visual.VisitProperties(reader);
        return reader.Padding;
    }

    /// <summary>Draws the place of a visual, with its margin around it and its padding in it.</summary>
    private static void DrawMark(PictureRecorder recorder, MarkedVisual visual, Theme theme)
    {
        var bounds = visual.Bounds;
        FillBetween(bounds.Inflate(visual.LaidOutMargin), bounds, theme[ThemeColor.Caution].WithAlpha(.3));
        FillBetween(bounds, bounds.Deflate(visual.LaidOutPadding), theme[ThemeColor.Ok].WithAlpha(.3));
        recorder.StrokeRect(bounds.Inflate(.5), new Stroke(1), theme[ThemeColor.Signal]);

        void FillBetween(RectF64 outer, RectF64 inner, Color color)
        {
            if (outer != inner)
            {
                using (recorder.ClipOut(inner))
                {
                    recorder.FillRect(outer, color);
                }
            }
        }
    }

    private void Draw(PictureRecorder recorder, MarkedVisual? shown)
    {
        var theme = _window.Scope!.Theme;
        var style = new ThemeText(10, LineHeight, 450, IsMono: true);
        var room = _window.Size;
        var maxText = room.Width - (2 * (Distance + Padding)) - LabelWidth;
        var statistics = _log.GetStatistics(_window, s_span);
        var lines = new List<(string Label, TextLayout Text)>();
        if (shown is { } visual)
        {
            Add("Visual", dropsFirst: false, visual.Name);
            if (visual.HasPlace)
            {
                Add("Place", dropsFirst: false, Text($"{visual.Bounds.Width:0.##} × {visual.Bounds.Height:0.##}"), Text($"at {visual.Bounds.Left:0.##}, {visual.Bounds.Top:0.##}"));
                Add("Space", dropsFirst: false, Text($"margin {Insets(visual.Margin)}"), Text($"padding {Insets(visual.Padding)}"));
            }
        }

        var frameLine = lines.Count;
        if (statistics.Frames > 0)
        {
            Add("Frame", dropsFirst: true, $"p50 {Ms(statistics.FrameTime.P50)}", $"p95 {Ms(statistics.FrameTime.P95)}", $"p99 {Ms(statistics.FrameTime.P99)} ms");
        }

        var bars = _times.AsSpan(0, statistics.Frames > 0 ? _log.CopyFrameTimes(_window, s_span, _times) : 0);
        if (statistics is { LateFrames: { } late, RefreshInterval: { } interval })
        {
            Add("Late", dropsFirst: false, Text($"{late} of {statistics.Frames} frames"), $"{Ms(interval)} ms each");
        }

        if (statistics.LastUpdate is { } update)
        {
            Add("Update", dropsFirst: true, $"p50 {Ms(statistics.UpdateTime.P50)}", $"p95 {Ms(statistics.UpdateTime.P95)}", $"p99 {Ms(statistics.UpdateTime.P99)} ms");
            var groups = update.RecordedGroups + update.ReusedGroups;
            Add("Last", dropsFirst: false, Text($"{update.Rounds} {(update.Rounds == 1 ? "round" : "rounds")}"), Text($"{update.Measured} measured"), Text($"{update.RecordedGroups} of {groups} recorded"));
        }

        if (statistics.Frames > 0 && statistics.Scenes > 0)
        {
            Add("Memory", dropsFirst: false, Text($"{statistics.AllocatedByUpdates / statistics.Scenes:N0} B an update"), Text($"{statistics.AllocatedByFrames / (statistics.Frames + statistics.HiddenFrames):N0} B a frame"));
        }

        Add("App", dropsFirst: false, _isAtRest ? "at rest" : "at work", Text($"{statistics.Frames} frames in {s_span.TotalSeconds} s"));

        // It leaves a part of a low window to the app. The first lines are the most useful ones, and the state is the last to go.
        var maxHeight = (room.Height * .65) - (2 * Padding);
        var hasBars = bars.Length > 0 && lines.Count > frameLine + 1 && ((frameLine + 2) * LineHeight) + BarsHeight <= maxHeight;
        while (lines.Count > 1 && (lines.Count * LineHeight) + (hasBars ? BarsHeight : 0) > maxHeight)
        {
            lines.RemoveAt(lines.Count - 2);
        }

        var textWidth = lines.Max(static line => line.Text.Width);
        _size = new SizeF64(Math.Ceiling(LabelWidth + textWidth + (2 * Padding)), (lines.Count * LineHeight) + (hasBars ? BarsHeight : 0) + (2 * Padding));
        var panel = new RectF64(default, _size);
        recorder.FillRoundedRect(new RoundedRectF64(panel, 6), theme[ThemeColor.Float]);
        recorder.StrokeRoundedRect(new RoundedRectF64(panel.Deflate(.5), 5.5), new Stroke(1), theme[ThemeColor.LineStrong]);
        var y = Padding;
        for (var i = 0; i < lines.Count; i++)
        {
            var (label, text) = lines[i];
            _application.Texts.Create(label, style, double.PositiveInfinity, isAtRight: false).Draw(recorder, new PointF64(Padding, y), theme[ThemeColor.InkSoft]);
            var isState = i == lines.Count - 1;
            text.Draw(recorder, new PointF64(Padding + LabelWidth, y), theme[isState ? (_isAtRest ? ThemeColor.OkInk : ThemeColor.SignalInk) : ThemeColor.Ink]);
            y += LineHeight;
            if (i == frameLine && hasBars)
            {
                DrawBars(recorder, bars, statistics.RefreshInterval, RectF64.FromSize(Padding + LabelWidth, y + 2, textWidth, BarsHeight - 4), theme);
                y += BarsHeight;
            }
        }

        // What does not fit goes, one part after the other.
        void Add(string label, bool dropsFirst, params ReadOnlySpan<string> parts)
        {
            while (true)
            {
                var text = _application.Texts.Create(string.Join(" · ", parts), style, double.PositiveInfinity, isAtRight: false);
                if (text.Width <= maxText || maxText <= 0)
                {
                    lines.Add((label, text));
                    return;
                }

                if (parts.Length == 1)
                {
                    // All characters have the same width.
                    var length = Math.Max(0, (int)(parts[0].Length * maxText / text.Width) - 1);
                    lines.Add((label, _application.Texts.Create($"{parts[0].AsSpan(0, length)}…", style, double.PositiveInfinity, isAtRight: false)));
                    return;
                }

                parts = dropsFirst ? parts[1..] : parts[..^1];
            }
        }
    }

    /// <summary>Draws a bar for each of the last frames. The newest one is at the right.</summary>
    private static void DrawBars(PictureRecorder recorder, ReadOnlySpan<TimeSpan> times, TimeSpan? interval, RectF64 place, Theme theme)
    {
        times = times[^Math.Min(times.Length, (int)(place.Width / BarStep))..];
        var highest = interval ?? TimeSpan.Zero;
        foreach (var time in times)
        {
            highest = time > highest ? time : highest;
        }

        if (highest <= TimeSpan.Zero)
        {
            return;
        }

        var x = place.Right - (times.Length * BarStep);
        foreach (var time in times)
        {
            var height = Math.Max(1, place.Height * (time / highest));
            recorder.FillRect(new RectF64(x, place.Bottom - height, x + BarWidth, place.Bottom), theme[time > interval ? ThemeColor.Caution : ThemeColor.Signal]);
            x += BarStep;
        }

        if (interval is { } limit)
        {
            var y = Math.Round(place.Bottom - (place.Height * (limit / highest)));
            recorder.FillRect(new RectF64(place.Left, y, place.Right, y + 1), theme[ThemeColor.LineStrong]);
        }
    }

    private static string Ms(TimeSpan time) => time.TotalMilliseconds switch
    {
        var ms and < 1 => ms.ToString("0.00", CultureInfo.InvariantCulture),
        var ms and < 100 => ms.ToString("0.0", CultureInfo.InvariantCulture),
        var ms => ms.ToString("0", CultureInfo.InvariantCulture),
    };

    private static string Insets(InsetsF64 insets) => insets.Left == insets.Right && insets.Top == insets.Bottom
        ? insets.Left == insets.Top ? Text($"{insets.Left:0.##}") : Text($"{insets.Left:0.##} {insets.Top:0.##}")
        : Text($"{insets.Left:0.##} {insets.Top:0.##} {insets.Right:0.##} {insets.Bottom:0.##}");

    private static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    /// <summary>What the panel tells about the visual under the pointer.</summary>
    private readonly record struct MarkedVisual
    {
        public required string Name { get; init; }

        public bool HasPlace { get; init; }

        public RectF64 Bounds { get; init; }

        public InsetsF64 Margin { get; init; }

        public InsetsF64 Padding { get; init; }

        public InsetsF64 LaidOutMargin { get; init; }

        public InsetsF64 LaidOutPadding { get; init; }
    }

    private sealed class PaddingReader : PropertyVisitor
    {
        public InsetsF64 Padding { get; private set; }

        public override void Visit<T>(Binding<T> property, PropertyText<T> text)
        {
            if (property.Accessor.Name == nameof(Padding) && property is Binding<InsetsF64> padding)
            {
                Padding = padding.Peek();
            }
        }
    }
}
