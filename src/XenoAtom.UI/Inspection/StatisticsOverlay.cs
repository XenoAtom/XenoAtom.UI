// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Runtime.InteropServices;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Inspection;

/// <summary>Shows what the frames of a window cost, above everything in it.</summary>
/// <remarks>
/// It changes at most four times a second while the app makes scenes or the window shows frames, and once more when there were none since. After this
/// nothing runs: the next frame wakes it, or code of the app that runs without one.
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
    private const int MaxReads = 3;

    private readonly Window _window;
    private readonly WindowView _view;
    private readonly Application _application;
    private readonly Action _onTime;
    private readonly Action _onFrame;
    private readonly AppInspector _inspector;
    private readonly FrameLog _log;
    private readonly IDisposable _listening;
    private readonly ITimer _timer;
    private readonly TimeSpan[] _times = new TimeSpan[80];
    private static readonly ThemeText s_style = new(10, LineHeight, 450, IsMono: true);
    private Segment? _segment;

    // The frames around visuals. Their places are those of the window.
    private Segment? _mark;

    // The roots of the groups that were recorded since the app was at rest: how many times, and whether since the last picture.
    private readonly Dictionary<Visual, (int Count, bool IsNew)> _redraws = [];
    private bool _startsAgain;

    private List<(string Label, TextLayout Text)> _lines = [];
    private OverlayContent _content;
    private SizeF64 _size;
    private bool _isWaiting;
    private bool _hasNewScene;
    private bool _isAtRest = true;
    private long _frameCount;
    private int _wakes;

    // What the last picture has cost.
    private TimeSpan _ownTime;
    private long _ownBytes;
    private TreeStatistics? _tree;
    private volatile bool _isDisposed;

    public StatisticsOverlay(Window window, AppInspector inspector, OverlayContent content)
    {
        _content = content;
        _window = window;
        _view = window.View!;
        _application = window.Application!;
        (_onTime, _onFrame) = (OnTime, OnFrame);
        _inspector = inspector;
        _log = inspector.Frames;
        _listening = _log.ListenTo(window);
        _log.CodeRan += OnCodeRan;
        WatchGroups();
        _timer = _application.TimeProvider.CreateTimer(static overlay => ((StatisticsOverlay)overlay!).OnTimer(), this, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        if (window.SceneNumber > 0)
        {
            _frameCount = _log.GetFrameCount(window);
            Refresh();
            WaitForFrame();
        }
    }

    /// <summary>Gets the lines of the panel, each with its label.</summary>
    public IEnumerable<string> Lines => _lines.Select(static line => $"{line.Label} {line.Text.Text}");

    /// <summary>Gets the groups that have a frame.</summary>
    public IReadOnlyDictionary<Visual, (int Count, bool IsNew)> Redraws => _redraws;

    /// <summary>Gets or sets what it shows. Another content comes at once.</summary>
    public OverlayContent Content
    {
        get => _content;
        set
        {
            if (value != _content)
            {
                _content = value;
                WatchGroups();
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
        if (Shows(OverlayContent.Visual))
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
            _log.CodeRan -= OnCodeRan;
            _log.WatchGroups(_window, null);
            if (_window.Frames is { } frames)
            {
                frames.FrameCame = null;
            }

            _listening.Dispose();
            _segment?.Release();
            _mark?.Release();
            (_segment, _mark) = (null, null);
        }
    }

    private bool Shows(OverlayContent content) => (_content & content) != 0;

    private void WatchGroups()
    {
        _redraws.Clear();
        _startsAgain = false;
        _log.WatchGroups(_window, Shows(OverlayContent.Redraws) ? OnRecorded : null);
    }

    private void OnRecorded(Visual root)
    {
        if (!ReferenceEquals(root.Window, _window))
        {
            // Hot reload tries another window with the same log.
            return;
        }

        if (_startsAgain)
        {
            _redraws.Clear();
            _startsAgain = false;
        }

        ref var entry = ref CollectionsMarshal.GetValueRefOrAddDefault(_redraws, root, out _);
        entry = (entry.Count + 1, true);
    }

    /// <summary>Code of the app that runs without a scene is what nobody sees otherwise, such as a timer that looks for something again and again.</summary>
    private void OnCodeRan()
    {
        _wakes++;
        if (Shows(OverlayContent.Statistics))
        {
            Wait();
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
            _application.Loop.PostTool(_view, _onTime);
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
        var hasWoken = _wakes > 0;
        Refresh();
        _startsAgain = _isAtRest;
        if (!_isAtRest || hasWoken)
        {
            Wait();
        }
        else
        {
            WaitForFrame();
        }
    }

    /// <summary>Waits for the next frame that comes without a scene: one that had to wait for the display, or one of something that moves.</summary>
    private void WaitForFrame()
    {
        if (_window.Frames is { } frames)
        {
            frames.FrameCame = OnFrameCame;
            if (_log.GetFrameCount(_window) != _frameCount)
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
            _application.Loop.PostTool(_view, _onFrame);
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
        var (start, allocated) = (_application.TimeProvider.GetTimestamp(), GC.GetAllocatedBytesForCurrentThread());
        var (segment, mark) = (_window.Segments.Rent(), (Segment?)null);
        try
        {
            var visual = default(MarkedVisual?);
            try
            {
                visual = Shows(OverlayContent.Visual) && _window.PointerPosition is { } position ? Describe(position) : null;
            }
            catch (Exception exception)
            {
                // Code of a visual, and the app must not end because of a tool.
                visual = new MarkedVisual { Name = $"failed, {exception.GetType().Name}" };
            }

            if (_redraws.Count > 0)
            {
                mark = _window.Segments.Rent();
                DrawRedraws(mark.Recorder);
            }

            if (visual is { HasPlace: true } marked)
            {
                mark ??= _window.Segments.Rent();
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

        segment = _window.Segments.Fit(segment);
        mark = mark is null ? null : _window.Segments.Fit(mark);

        // The scenes that show the old picture still use it.
        _segment?.Release();
        _mark?.Release();
        (_segment, _mark) = (segment, mark);
        Version++;
        _wakes = 0;
        _window.InvalidateOverlay();
        (_ownTime, _ownBytes) = (_application.TimeProvider.GetElapsedTime(start), GC.GetAllocatedBytesForCurrentThread() - allocated);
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
            Reads = GetReads(visual),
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
        return found is null ? null : Secrets.Find(found) ?? found;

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

    /// <summary>Gets the values of the app behind all that a visual reads. Its own properties are left out: each visual reads a dozen of them.</summary>
    private IReadOnlyList<string> GetReads(Visual visual)
    {
        if (SnapshotBuilder.IsSecret(visual))
        {
            return [];
        }

        var values = new List<string>();
        foreach (var run in _inspector.Read(secrets => new SourceReader(secrets).ReadRuns(visual)))
        {
            foreach (var read in run.Reads)
            {
                Add(read);
            }
        }

        return [.. values.Distinct()];

        void Add(ValueSource source)
        {
            if (source.Sources.IsEmpty && source.Target.IsNone)
            {
                values.Add($"{source.Name}{(source.IsSecret ? " is a secret" : source.Value is { } value ? $" = {value}" : "")}");
            }

            foreach (var next in source.Sources)
            {
                Add(next);
            }
        }
    }

    /// <summary>Draws a frame around each group that was recorded, with how many times.</summary>
    private void DrawRedraws(PictureRecorder recorder)
    {
        var theme = _window.Scope!.Theme;
        foreach (var (root, (count, isNew)) in _redraws)
        {
            if (!ReferenceEquals(root.Window, _window))
            {
                // It has left. Removing the current entry is allowed.
                _redraws.Remove(root);
                continue;
            }

            var bounds = SnapshotBuilder.GetVisibleBounds(root);
            if (bounds.Width <= 2 || bounds.Height <= 2)
            {
                continue;
            }

            var color = theme[isNew ? ThemeColor.Caution : ThemeColor.InkSoft];
            recorder.StrokeRect(bounds.Deflate(1), new Stroke(2), color);
            var text = _application.Texts.Create(count.ToString(CultureInfo.InvariantCulture), s_style, double.PositiveInfinity, isAtRight: false);
            var label = RectF64.FromSize(bounds.Left, bounds.Top, text.Width + 6, LineHeight);
            recorder.FillRect(label, theme[ThemeColor.Float]);
            recorder.StrokeRect(label.Deflate(.5), new Stroke(1), color);
            text.Draw(recorder, new PointF64(label.Left + 3, label.Top), theme[ThemeColor.Ink]);
            _redraws[root] = (count, false);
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
        var room = _window.Size;
        var maxText = room.Width - (2 * (Distance + Padding)) - LabelWidth;
        var lines = new List<(string Label, TextLayout Text)>();
        if (shown is { } visual)
        {
            Add("Visual", dropsFirst: false, visual.Name);
            if (visual.HasPlace)
            {
                Add("Place", dropsFirst: false, Text($"{visual.Bounds.Width:0.##} × {visual.Bounds.Height:0.##}"), Text($"at {visual.Bounds.Left:0.##}, {visual.Bounds.Top:0.##}"));
                Add("Space", dropsFirst: false, Text($"margin {Insets(visual.Margin)}"), Text($"padding {Insets(visual.Padding)}"));
                if (visual.Reads.Count == 0)
                {
                    Add("Reads", dropsFirst: false, "nothing of the app");
                }

                for (var i = 0; i < Math.Min(visual.Reads.Count, MaxReads); i++)
                {
                    var more = i == MaxReads - 1 ? visual.Reads.Count - MaxReads : 0;
                    Add(i == 0 ? "Reads" : "", dropsFirst: false, more == 0 ? [visual.Reads[i]] : [visual.Reads[i], Text($"{more} more")]);
                }
            }
        }

        var frameLine = lines.Count;
        var statistics = default(FrameStatistics);
        ReadOnlySpan<TimeSpan> bars = [];
        if (Shows(OverlayContent.Statistics))
        {
            statistics = _log.GetStatistics(_window, s_span);
            bars = _times.AsSpan(0, statistics.Frames > 0 ? _log.CopyFrameTimes(_window, s_span, _times) : 0);
            AddStatistics();
        }

        _lines = lines;
        if (lines.Count == 0)
        {
            _size = default;
            return;
        }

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
            _application.Texts.Create(label, s_style, double.PositiveInfinity, isAtRight: false).Draw(recorder, new PointF64(Padding, y), theme[ThemeColor.InkSoft]);
            var isState = i == lines.Count - 1 && Shows(OverlayContent.Statistics);
            text.Draw(recorder, new PointF64(Padding + LabelWidth, y), theme[isState ? (_isAtRest ? ThemeColor.OkInk : ThemeColor.SignalInk) : ThemeColor.Ink]);
            y += LineHeight;
            if (i == frameLine && hasBars)
            {
                DrawBars(recorder, bars, statistics.RefreshInterval, RectF64.FromSize(Padding + LabelWidth, y + 2, textWidth, BarsHeight - 4), theme);
                y += BarsHeight;
            }
        }

        void AddStatistics()
        {
            if (statistics.Frames > 0)
            {
                Add("Frame", dropsFirst: true, $"p50 {Ms(statistics.FrameTime.P50)}", $"p95 {Ms(statistics.FrameTime.P95)}", $"p99 {Ms(statistics.FrameTime.P99)} ms");
            }

            if (statistics is { LateFrames: { } late, RefreshInterval: { } interval })
            {
                var missed = statistics.MissedFrames is > 0 and { } count ? Text($" · {count} missed") : "";
                var last = late > 0 && _log.GetLateFrames(_window, s_span) is [.., { } frame] ? $" · {(frame.Step == FrameStep.Draw ? "draw" : "present")} {Ms(frame.Step == FrameStep.Draw ? frame.DrawTime : frame.PresentTime)} ms" : "";
                Add("Late", dropsFirst: false, Text($"{late} of {statistics.Frames} frames{missed}{last}"), $"{Ms(interval)} ms each");
            }

            if (statistics.LastInput is { } input)
            {
                Add(
                    "Input", dropsFirst: false, $"{Ms(input.Total)} ms", $"queue {Ms(input.Queue)}", $"app {Ms(input.Handler + input.Update)}", $"wait {Ms(input.Wait)}",
                    $"draw {Ms(input.Draw + input.Present)}{(input.Display is { } display ? $" · display {Ms(display)}" : "")}");
            }

            if (statistics.LastUpdate is { } update)
            {
                Add("Update", dropsFirst: true, $"p50 {Ms(statistics.UpdateTime.P50)}", $"p95 {Ms(statistics.UpdateTime.P95)}", $"p99 {Ms(statistics.UpdateTime.P99)} ms");
                var groups = update.RecordedGroups + update.ReusedGroups;
                Add("Last", dropsFirst: false, Count(update.Rounds, "round"), Text($"{update.Measured} measured"), Text($"{update.RecordedGroups} of {groups} recorded"));
            }

            if (statistics.Frames > 0 && statistics.Scenes > 0)
            {
                var collections = statistics.Collections > 0 ? Text($" · {statistics.Collections} GC in {Ms(statistics.PauseTime)} ms") : "";
                Add("Memory", dropsFirst: false, Text($"{statistics.AllocatedByUpdates / statistics.Scenes:N0} B an update"), Text($"{statistics.AllocatedByFrames / (statistics.Frames + statistics.HiddenFrames):N0} B a frame{collections}"));
            }

            if (_isAtRest)
            {
                // It looks at each visual, so it is not done while the app works.
                _tree = _inspector.CountTree();
            }

            if (_tree is { } tree)
            {
                Add("Tree", dropsFirst: false, Count(tree.Visuals, "visual"), Count(tree.Groups, "group"), Count(tree.Runs, "run"));
            }

            if (Version > 0)
            {
                Add("Panel", dropsFirst: false, $"{Ms(_ownTime)} ms", Text($"{_ownBytes / 1024.0:N0} KB for this picture"));
            }

            var state = !_isAtRest ? "at work" : _wakes == 0 ? "at rest" : Text($"at rest, but woken {_wakes} × by code");
            Add("App", dropsFirst: false, state, Text($"{statistics.Frames} frames in {s_span.TotalSeconds} s"));
        }

        // What does not fit goes, one part after the other.
        void Add(string label, bool dropsFirst, params ReadOnlySpan<string> parts)
        {
            while (true)
            {
                var text = _application.Texts.Create(string.Join(" · ", parts), s_style, double.PositiveInfinity, isAtRight: false);
                if (text.Width <= maxText || maxText <= 0)
                {
                    lines.Add((label, text));
                    return;
                }

                if (parts.Length == 1)
                {
                    // All characters have the same width.
                    var length = Math.Max(0, (int)(parts[0].Length * maxText / text.Width) - 1);
                    lines.Add((label, _application.Texts.Create($"{parts[0].AsSpan(0, length)}…", s_style, double.PositiveInfinity, isAtRight: false)));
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

    private static string Count(int count, string name) => Text($"{count:N0} {name}{(count == 1 ? "" : "s")}");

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

        public IReadOnlyList<string> Reads { get; init; }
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
