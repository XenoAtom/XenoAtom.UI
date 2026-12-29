// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Inspection;

/// <summary>Shows what the frames of a window cost, above everything in it.</summary>
/// <remarks>
/// It changes at most four times a second while the app makes scenes, and once more when the app has made none since. After this nothing runs.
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
    private PointF64? _pointer;
    private SizeF64 _size;
    private bool _isWaiting;
    private bool _hasNewScene;
    private bool _isDisposed;

    public StatisticsOverlay(Window window, FrameLog log, OverlayContent content)
    {
        _content = content;
        _window = window;
        _application = window.Application!;
        _log = log;
        _listening = log.Listen();
        _timer = _application.TimeProvider.CreateTimer(static overlay => ((StatisticsOverlay)overlay!).OnTimer(), this, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        Refresh(isAtRest: true);
    }

    /// <summary>Gets or sets what it shows.</summary>
    public OverlayContent Content
    {
        get => _content;
        set
        {
            if (value != _content)
            {
                _content = value;
                Refresh(isAtRest: !_isWaiting);
            }
        }
    }

    /// <summary>The pointer has moved, or has left the window.</summary>
    public void MovePointer(PointF64? position)
    {
        _pointer = position;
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
        catch (ObjectDisposedException)
        {
            // The application has ended in this moment.
        }
    }

    private void OnTime()
    {
        if (_isDisposed)
        {
            return;
        }

        _isWaiting = false;
        var isAtRest = !_hasNewScene;
        _hasNewScene = false;
        Refresh(isAtRest);
        if (!isAtRest)
        {
            Wait();
        }
    }

    private void Refresh(bool isAtRest)
    {
        // The scenes that show the old picture still use it.
        _segment?.Release();
        _mark?.Release();
        _segment = _window.Segments.Rent();
        _mark = null;
        var visual = _content == OverlayContent.StatisticsAndVisual && _pointer is { } position ? FindVisual(position) : null;
        var padding = visual is null ? default : GetPadding(visual);
        if (visual is not null)
        {
            _mark = _window.Segments.Rent();
            DrawMark(_mark.Recorder, visual, padding, _window.Scope!.Theme);
        }

        Draw(_segment.Recorder, isAtRest, visual, padding);
        Version = _window.TakeOverlayVersion();
        _window.InvalidateOverlay();
    }

    /// <summary>Finds the innermost visual at a place, also one that takes no pointer. Of a secret it finds nothing that is in it.</summary>
    private Visual? FindVisual(PointF64 position)
    {
        Visual? found = null;
        for (var i = _window.Layers.Count - 1; i >= 0 && found is null; i--)
        {
            // A layer is as large as the window. What counts is in it.
            found = Find(_window.Layers[i]) is { } inLayer and not Layer ? inLayer : null;
        }

        found ??= Find(_window);
        for (var around = found; around is not null; around = around.Parent)
        {
            if (SnapshotBuilder.Describe(around).IsSecret)
            {
                found = around;
            }
        }

        return found;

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
        if (!SnapshotBuilder.IsSecret(visual))
        {
            foreach (var property in PropertyReader.Read(visual))
            {
                if (property.Name == "Padding" && InsetsF64.TryParse(property.Value, out var padding))
                {
                    return padding;
                }
            }
        }

        return default;
    }

    /// <summary>Draws the place of a visual, with its margin around it and its padding in it.</summary>
    private static void DrawMark(PictureRecorder recorder, Visual visual, InsetsF64 padding, Theme theme)
    {
        var bounds = SnapshotBuilder.GetBounds(visual);
        FillBetween(bounds.Inflate(visual.Margin), bounds, theme[ThemeColor.Caution].WithAlpha(.3));
        FillBetween(bounds, bounds.Deflate(padding), theme[ThemeColor.Ok].WithAlpha(.3));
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

    private void Draw(PictureRecorder recorder, bool isAtRest, Visual? visual, InsetsF64 padding)
    {
        var theme = _window.Scope!.Theme;
        var style = new ThemeText(10, LineHeight, 450, IsMono: true);
        var room = _window.Size;
        var maxText = room.Width - (2 * (Distance + Padding)) - LabelWidth;
        var statistics = _log.GetStatistics(_window, s_span);
        var lines = new List<(string Label, TextLayout Text)>();
        if (visual is not null)
        {
            var id = visual.Id is { } name ? $" #{name}" : "";
            var bounds = SnapshotBuilder.GetBounds(visual);
            Add("Visual", dropsFirst: false, $"{SnapshotBuilder.GetTypeName(visual)}{id} [{visual.GetNodeRef()}]");
            Add("Place", dropsFirst: false, Text($"{bounds.Width:0.##} × {bounds.Height:0.##}"), Text($"at {bounds.Left:0.##}, {bounds.Top:0.##}"));
            Add("Space", dropsFirst: false, Text($"margin {Insets(visual.Margin)}"), Text($"padding {Insets(padding)}"));
        }

        var frameLine = lines.Count;
        if (statistics.Frames > 0)
        {
            Add("Frame", dropsFirst: true, $"p50 {Ms(statistics.FrameTime.P50)}", $"p95 {Ms(statistics.FrameTime.P95)}", $"p99 {Ms(statistics.FrameTime.P99)} ms");
        }

        var bars = _times.AsSpan(0, _log.CopyFrameTimes(_window, _times));
        if (statistics is { LateFrames: { } late, RefreshInterval: { } interval })
        {
            Add("Late", dropsFirst: false, Text($"{late} of {statistics.Frames} frames"), $"over {Ms(interval)} ms");
        }

        if (statistics.LastUpdate is { } update)
        {
            Add("Update", dropsFirst: true, $"p50 {Ms(statistics.UpdateTime.P50)}", $"p95 {Ms(statistics.UpdateTime.P95)}", $"p99 {Ms(statistics.UpdateTime.P99)} ms");
            var groups = update.RecordedGroups + update.ReusedGroups;
            Add("Last", dropsFirst: false, Text($"{update.Rounds} {(update.Rounds == 1 ? "round" : "rounds")}"), Text($"{update.Measured} measured"), Text($"{update.RecordedGroups} of {groups} recorded"));
        }

        if (statistics.Frames > 0 && statistics.Scenes > 0)
        {
            Add("Memory", dropsFirst: false, Text($"{statistics.AllocatedByUpdates / statistics.Scenes:N0} B an update"), Text($"{statistics.AllocatedByFrames / statistics.Frames:N0} B a frame"));
        }

        Add("App", dropsFirst: false, isAtRest ? "at rest" : "at work", Text($"{statistics.Frames} frames in {s_span.TotalSeconds} s"));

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
            text.Draw(recorder, new PointF64(Padding + LabelWidth, y), theme[isState ? (isAtRest ? ThemeColor.OkInk : ThemeColor.SignalInk) : ThemeColor.Ink]);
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
                if (text.Width <= maxText || parts.Length == 1)
                {
                    lines.Add((label, text));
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
}
