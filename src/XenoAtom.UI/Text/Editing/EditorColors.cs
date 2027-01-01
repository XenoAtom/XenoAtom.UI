// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Text;

/// <summary>
/// Gives the lines of an editor the colors of an <see cref="ITextColorizer"/>. One job at a time runs on another thread: first for the lines that are seen, and then for the states of all
/// others. A change of the text ends it. What it has found until then goes with the text, so somebody who writes all the time gets colors too.
/// </summary>
/// <param name="lines">The lines.</param>
/// <param name="keepText">Lets the text stay as it is for another thread, whoever writes on. It returns whether that is the text that the lines have.</param>
/// <param name="changed">Called when lines that have glyphs have got other colors.</param>
internal sealed class EditorColors(EditorLines lines, Func<bool> keepText, Action changed)
{
    /// <summary>A line that is longer has no colors. Its glyphs come in parts, and nobody reads code in it.</summary>
    internal const int LongestLine = 20_000;

    // How many lines are gone through to find the state of one. When a known one is farther away, the state is a guess until the job has been there.
    private const int MaxWalk = 256;
    private const int GuessWalk = 64;

    // How many characters a quick colorizer sees on the UI thread after a change, and another thread sees before it tells what it has found.
    private const int QuickLength = 32 * 1024;
    private const int JobLength = 1024 * 1024;

    private readonly ColorStates _states = new();
    private readonly ColorScan _quickScan = new();

    // The states at the starts of the lines after a known one, for lines that are asked for from the end to the start.
    private readonly List<TextColorState> _walk = [];
    private int _walkStart = -1;

    private ITextColorizer? _colorizer;

    // One that has thrown an exception, and is not asked again.
    private ITextColorizer? _failed;
    private EditorPartRenderer? _renderer;
    private Theme? _theme;
    private TextNode? _root;
    private List<TextColorSpan> _made = [];
    private Job? _job;

    // The lines that can have other colors than before.
    private ColorRange _old = ColorRange.None;

    // Whether somebody has asked for a line whose colors another thread still looks for.
    private bool _isAwaited;

    /// <summary>Gets whether nothing is left to do.</summary>
    public bool IsDone => _colorizer is null || (_job is null && _states.AreRight);

    /// <summary>Gets the states, for a test.</summary>
    internal ColorStates States => _states;

    private bool IsQuick => _colorizer is { IsQuick: true };

    /// <summary>Shows another text.</summary>
    public void Load(TextNode? root)
    {
        _root = root;
        Reset();
    }

    /// <summary>Goes with the changes of the text. The lines have done so already.</summary>
    public void Apply(TextNode? root, ReadOnlySpan<TextChange> changes)
    {
        _root = root;
        if (_colorizer is null || changes.IsEmpty)
        {
            return;
        }

        _walkStart = -1;
        _states.Apply(changes);
        _job?.Move(changes);
        foreach (ref readonly var change in changes)
        {
            _old.Move(change);
            _old.Add(new ColorRange(change.FirstLineIndex, change.FirstLineIndex + change.NewLineCount));
        }
    }

    /// <summary>Sets who finds the colors, and who says how they look.</summary>
    public void Set(ITextColorizer? colorizer, EditorPartRenderer? renderer, Theme theme)
    {
        if (ReferenceEquals(colorizer, _failed))
        {
            colorizer = null;
        }

        if (ReferenceEquals(colorizer, _colorizer) && ReferenceEquals(renderer, _renderer) && ReferenceEquals(theme, _theme))
        {
            return;
        }

        var isOther = !ReferenceEquals(colorizer, _colorizer);
        (_colorizer, _renderer, _theme) = (colorizer, renderer, theme);
        if (isOther)
        {
            Reset();
        }

        lines.FindColors = colorizer is null ? null : FindColors;
        lines.Invalidate(0, int.MaxValue);

        // No glyph of before is drawn again, and a palette looks different in each theme.
        lines.Colors.Clear();
    }

    /// <summary>Brings the lines that have glyphs to the text as it is now, as far as this can be done at once. It comes before the glyphs are made.</summary>
    public void Update()
    {
        if (_colorizer is not { } colorizer)
        {
            return;
        }

        try
        {
            if (!IsQuick)
            {
                return;
            }

            if (_job is null && _states.TryBegin(_quickScan))
            {
                _quickScan.Run(_root, colorizer, QuickLength, mustFind: false, default);
                Take(_quickScan);
            }

            PaintOld();
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    /// <summary>Lets another thread find what is not known yet.</summary>
    public void Start(Application application)
    {
        if (_colorizer is not { } colorizer)
        {
            return;
        }

        if (_job is { } last)
        {
            if (!IsQuick && !last.HasPaint && HasOld())
            {
                // What somebody sees comes first.
                last.Yield();
            }

            return;
        }

        if (_states.AreRight && (IsQuick || !HasOld()))
        {
            // The job and its lists are only for work.
            return;
        }

        if (!keepText())
        {
            // A frame comes for the text of now, and asks again.
            return;
        }

        var job = new Job(this, application, _root, colorizer);
        if (!IsQuick && job.Paint.Prepare(lines.Kept, _states))
        {
            job.HasPaint = true;
        }
        else if (!_states.TryBegin(job.Scan))
        {
            return;
        }

        _job = job;
        _ = Task.Run(job.Run);
    }

    /// <summary>Ends the work, because nobody sees the editor any more. When somebody does again, it goes on.</summary>
    public void Stop() => _job?.Cancel();

    /// <summary>Adds the colors of a part of a line, for its glyphs.</summary>
    private void FindColors(EditorLine line, EditorLinePart part, List<TextSpan> spans)
    {
        var colors = line.Colors;
        if (!colors.IsRight && IsQuick)
        {
            try
            {
                Paint(line, lines.FindBefore(line) is { Colors.IsRight: true } before ? before.Colors.End : GetState(line.Index));
            }
            catch (Exception exception)
            {
                Fail(exception);
                return;
            }
        }

        var end = part.Start + part.Length;
        foreach (ref readonly var span in CollectionsMarshal.AsSpan(colors.Spans))
        {
            var (first, last) = (Math.Max(span.Start, part.Start), Math.Min(span.End, end));
            if (first >= last)
            {
                continue;
            }

            var color = CodeInks.Get(span.Color, _renderer?.GetTextColor(span.Kind) ?? default, _theme!, ThemeColor.Plate);
            if (!color.IsInherited || span.Weight != 0 || span.Decorations != 0)
            {
                spans.Add(new TextSpan(first - part.Start, last - first) { Color = color, Weight = span.Weight, Decorations = span.Decorations });
            }
        }
    }

    /// <summary>Gets the parts of a line until the next call. A pending result is not the same as a line without comments or strings.</summary>
    public bool TryGetSpans(int index, out ReadOnlySpan<TextColorSpan> spans)
    {
        spans = default;
        if (_colorizer is null)
        {
            return true;
        }

        var line = lines.Find(index);
        if (line is { Colors.IsRight: true })
        {
            spans = CollectionsMarshal.AsSpan(line.Colors.Spans);
            return true;
        }

        if (!IsQuick)
        {
            _isAwaited |= line is not null;
            return false;
        }

        _made.Clear();
        try
        {
            Find(_root, _colorizer, index, GetState(index), _made);
        }
        catch (Exception exception)
        {
            Fail(exception);
            return false;
        }

        spans = CollectionsMarshal.AsSpan(_made);
        return true;
    }

    private void Reset()
    {
        _states.Reset();
        _quickScan.Begin(default, 0);
        _walk.Clear();
        _job?.Cancel();
        _job = null;
        (_walkStart, _old, _isAwaited) = (-1, ColorRange.None, false);
        foreach (var line in lines.Kept)
        {
            line.Colors.Clear();
        }
    }

    /// <summary>The colorizer of the app has an error. The text stays, without colors, and the app hears of it as of any other error.</summary>
    private void Fail(Exception exception)
    {
        Reset();
        (_failed, _colorizer) = (_colorizer, null);

        // Glyphs that are there already have the colors of before. This can be in the middle of a frame, so the next one makes them again.
        lines.FindColors = null;
        lines.Invalidate(0, int.MaxValue);
        Dispatcher.Current.Post(static state =>
        {
            state.Changed();
            state.Error.Throw();
        }, (Changed: changed, Error: ExceptionDispatchInfo.Capture(exception)));
    }

    // ---- On the UI thread

    private void PaintOld()
    {
        if (_old.IsEmpty)
        {
            return;
        }

        var old = _old;
        _old = ColorRange.None;
        EditorLine? before = null;
        foreach (var line in lines.Kept)
        {
            var colors = line.Colors;
            TextColorState state;
            if (before is not null && before.Index + 1 == line.Index)
            {
                state = before.Colors.End;
            }
            else if (colors.IsRight && (line.Index < old.First || line.Index >= old.End))
            {
                state = colors.Start;
            }
            else
            {
                state = GetState(line.Index);
            }

            before = line;
            if ((!colors.IsRight || colors.Start != state) && Paint(line, state))
            {
                lines.Invalidate(line.Index, 1);
            }
        }
    }

    /// <summary>Finds the colors of a line.</summary>
    /// <returns>Whether they are other ones than before.</returns>
    private bool Paint(EditorLine line, TextColorState state)
    {
        _made.Clear();
        var end = Find(_root, _colorizer!, line.Index, state, _made);
        return line.Colors.Set(state, end, ref _made);
    }

    /// <summary>Finds the colors of a line and the state for the next one.</summary>
    private static TextColorState Find(TextNode? root, ITextColorizer colorizer, int index, TextColorState state, List<TextColorSpan> spans)
    {
        var line = TextNode.GetLine(root, index);
        if (line.Length > LongestLine)
        {
            return state;
        }

        using var buffer = new PooledBuffer<char>(line.Length);
        new TextOfNode(root).CopyTo(line.Start, buffer.Span);
        return colorizer.ColorLine(buffer.Span, state, new TextColorSpans(spans));
    }

    /// <summary>Gets the state at the start of a line, or a guess.</summary>
    private TextColorState GetState(int line)
    {
        var start = GetStart(_states, line);
        if (_walkStart != start.Line)
        {
            _walkStart = start.Line;
            _walk.Clear();
            _walk.Add(start.State);
        }

        // Somebody who goes from line to line, on either way, sees each of them once.
        var last = _walk.Count - 1;
        return line - start.Line <= last ? _walk[line - start.Line] : Walk(_root, _colorizer!, new LineState(start.Line + last, _walk[last]), line, _walk);
    }

    private static LineState GetStart(ColorStates states, int line)
    {
        var start = states.Find(line);
        return line - start.Line <= MaxWalk ? start : new LineState(line - GuessWalk, default);
    }

    /// <summary>Goes from a line whose state is known to another one, and remembers all states behind the first one when there is a list for them.</summary>
    private static TextColorState Walk(TextNode? root, ITextColorizer colorizer, LineState start, int line, List<TextColorState>? passed, CancellationToken cancel = default)
    {
        var state = start.State;
        if (start.Line == line)
        {
            return state;
        }

        using var reader = new DocumentLineReader(root, start.Line) { LongestText = LongestLine };
        for (var i = start.Line; i < line && !cancel.IsCancellationRequested && reader.MoveNext(); i++)
        {
            if (reader.Line.Length <= LongestLine)
            {
                state = colorizer.ColorLine(reader.Text, state, default);
            }

            passed?.Add(state);
        }

        return state;
    }

    /// <summary>Takes the states that a scan has found.</summary>
    private void Take(ColorScan scan)
    {
        var found = _states.End(scan);
        if (!found.IsEmpty)
        {
            _walkStart = -1;
            _old.Add(found);
        }
    }

    private void End(Job job)
    {
        if (!ReferenceEquals(job, _job))
        {
            // It was for another text.
            return;
        }

        _job = null;
        if (job.Error is { } error)
        {
            Fail(error);
            return;
        }

        if (job.HasPaint)
        {
            var hasOther = false;
            foreach (ref readonly var result in CollectionsMarshal.AsSpan(job.Paint.Results))
            {
                if (lines.Find(result.Index) is not { } line)
                {
                    continue;
                }

                _made.Clear();
                _made.AddRange(CollectionsMarshal.AsSpan(job.Paint.Spans).Slice(result.First, result.Count));
                if (line.Colors.Set(result.Start, result.End, ref _made))
                {
                    lines.Invalidate(line.Index, 1);
                    hasOther = true;
                }
            }

            if (_isAwaited && job.Paint.Results.Count > 0)
            {
                // The marks of two brackets depend on what is known, also when no letter gets another color.
                _isAwaited = false;
                lines.Invalidate(0, 0);
                hasOther = true;
            }

            if (hasOther)
            {
                changed();
            }
        }
        else
        {
            Take(job.Scan);
            if (MarkOld())
            {
                changed();
            }
        }

        if (job.IsStopped)
        {
            // When there is a window again, it goes on.
            changed();
            return;
        }

        Start(job.Application);
    }

    private bool HasOld()
    {
        foreach (var line in lines.Kept)
        {
            if (!line.Colors.IsRight)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Lets the lines that have glyphs get their colors again when the states there are other ones.</summary>
    /// <returns>Whether there are some.</returns>
    private bool MarkOld()
    {
        var hasOld = false;
        foreach (var line in lines.Kept)
        {
            if (line.Index >= _old.First && line.Index < _old.End)
            {
                hasOld = true;
                line.Colors.IsRight &= IsQuick;
            }
        }

        if (!hasOld || !IsQuick)
        {
            _old = ColorRange.None;
        }

        return hasOld && IsQuick;
    }

    /// <summary>The work of another thread.</summary>
    private sealed class Job(EditorColors owner, Application application, TextNode? root, ITextColorizer colorizer)
    {
        private readonly CancellationTokenSource _cancel = new();
        private readonly List<TextChange> _changes = [];

        public Application Application => application;

        public ColorScan Scan { get; } = new();

        public LinePainter Paint { get; } = new();

        /// <summary>Gets or sets whether it is about the lines that are seen, and not about the states.</summary>
        public bool HasPaint { get; set; }

        /// <summary>Gets whether nobody wants the next one.</summary>
        public bool IsStopped { get; private set; }

        public Exception? Error { get; private set; }

        /// <summary>Ends it soon. What it has found until then is right.</summary>
        public void Yield() => _cancel.Cancel();

        public void Cancel()
        {
            IsStopped = true;
            Yield();
        }

        /// <summary>Goes with the changes of the text. The next job begins sooner then.</summary>
        public void Move(ReadOnlySpan<TextChange> changes)
        {
            Yield();
            _changes.AddRange(changes);
        }

        public void Run()
        {
            try
            {
                if (HasPaint)
                {
                    Paint.Run(root, colorizer, _cancel.Token);
                }
                else
                {
                    Scan.Run(root, colorizer, JobLength, mustFind: true, _cancel.Token);
                }
            }
            catch (Exception exception)
            {
                Error = exception;
            }

            try
            {
                application.Dispatcher.Post(static job => job.End(), this);
            }
            catch (InvalidOperationException)
            {
                // The application has ended.
            }
        }

        private void End()
        {
            foreach (ref readonly var change in CollectionsMarshal.AsSpan(_changes))
            {
                Scan.Move(change);
                Paint.Move(change);
            }

            owner.End(this);
        }
    }

    /// <summary>Finds the colors of lines on another thread.</summary>
    private sealed class LinePainter
    {
        private readonly List<Item> _items = [];

        /// <summary>Gets what it has found.</summary>
        public List<Result> Results { get; } = [];

        /// <summary>Gets the parts of all lines, one line after the other.</summary>
        public List<TextColorSpan> Spans { get; } = [];

        /// <summary>Finds out what there is to do.</summary>
        /// <returns>Whether there is something.</returns>
        public bool Prepare(ReadOnlySpan<EditorLine> lines, ColorStates states)
        {
            EditorLine? before = null;
            foreach (var line in lines)
            {
                var colors = line.Colors;
                if (_items.Count > 0 || !colors.IsRight)
                {
                    // The first one needs the state of the line before, and so does one behind lines that are folded.
                    var follows = before is not null && before.Index + 1 == line.Index;
                    var from = _items.Count == 0 && follows ? new LineState(line.Index, before!.Colors.End) : colors.IsRight ? new LineState(line.Index, colors.Start) : GetStart(states, line.Index);
                    _items.Add(new Item(line.Index, _items.Count > 0 && follows, from, colors.IsRight, colors.Start, colors.End));
                }

                before = line;
            }

            return _items.Count > 0;
        }

        public void Move(in TextChange change)
        {
            var kept = 0;
            foreach (ref var result in CollectionsMarshal.AsSpan(Results))
            {
                if (result.Index < change.FirstLineIndex || result.Index >= change.FirstLineIndex + change.OldLineCount)
                {
                    Results[kept++] = result with { Index = ColorRange.MoveLine(result.Index, change) };
                }
            }

            Results.RemoveRange(kept, Results.Count - kept);
        }

        public void Run(TextNode? root, ITextColorizer colorizer, CancellationToken cancel)
        {
            var (state, made) = (default(TextColorState), new List<TextColorSpan>());
            foreach (ref readonly var item in CollectionsMarshal.AsSpan(_items))
            {
                if (cancel.IsCancellationRequested)
                {
                    return;
                }

                state = item.Follows ? state : Walk(root, colorizer, item.From, item.Index, null, cancel);
                if (cancel.IsCancellationRequested)
                {
                    return;
                }

                if (item.IsRight && item.State == state)
                {
                    state = item.End;
                    continue;
                }

                made.Clear();
                var end = Find(root, colorizer, item.Index, state, made);
                Results.Add(new Result(item.Index, state, end, Spans.Count, made.Count));
                Spans.AddRange(made);
                state = end;
            }
        }

        private readonly record struct Item(int Index, bool Follows, LineState From, bool IsRight, TextColorState State, TextColorState End);

        public readonly record struct Result(int Index, TextColorState Start, TextColorState End, int First, int Count);
    }
}

/// <summary>The colors of a line, and what its colorizer has said at both ends.</summary>
internal sealed class LineColors
{
    private List<TextColorSpan> _spans = [];

    public List<TextColorSpan> Spans => _spans;

    /// <summary>Gets the state at the start of the line.</summary>
    public TextColorState Start { get; private set; }

    /// <summary>Gets the state for the next line.</summary>
    public TextColorState End { get; private set; }

    /// <summary>Gets or sets whether they are those of the text of now. Otherwise they are the ones of before, which are better than none.</summary>
    public bool IsRight { get; set; }

    public void Clear()
    {
        _spans.Clear();
        Start = End = default;
        IsRight = false;
    }

    /// <summary>Takes other ones.</summary>
    /// <param name="start">The state at the start.</param>
    /// <param name="end">The state for the next line.</param>
    /// <param name="spans">The parts. It gets the memory of the ones of before.</param>
    /// <returns>Whether the parts are not the same.</returns>
    public bool Set(TextColorState start, TextColorState end, ref List<TextColorSpan> spans)
    {
        (Start, End, IsRight) = (start, end, true);
        if (CollectionsMarshal.AsSpan(_spans).SequenceEqual(CollectionsMarshal.AsSpan(spans)))
        {
            return false;
        }

        (_spans, spans) = (spans, _spans);
        return true;
    }

    /// <summary>Goes with a change of the text until there are other ones.</summary>
    /// <param name="start">Where the text begins in the line that has gone.</param>
    /// <param name="oldLength">How much has gone.</param>
    /// <param name="newLength">How much has come.</param>
    public void Move(int start, int oldLength, int newLength)
    {
        IsRight = false;
        var kept = 0;
        foreach (var span in CollectionsMarshal.AsSpan(_spans))
        {
            // What is written behind a word belongs to it, as mostly.
            var first = span.Start < start ? span.Start : span.Start >= start + oldLength ? span.Start + newLength - oldLength : start + newLength;
            var last = span.End < start ? span.End : span.End >= start + oldLength ? span.End + newLength - oldLength : start;
            if (last > first)
            {
                _spans[kept++] = span with { Start = first, Length = last - first };
            }
        }

        _spans.RemoveRange(kept, _spans.Count - kept);
    }
}
