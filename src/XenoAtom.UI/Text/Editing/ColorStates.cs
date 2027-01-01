// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Text;

/// <summary>
/// What an <see cref="ITextColorizer"/> has said at the start of some lines of a text, about each 64th one, so that nobody has to begin at the first line. It also knows what is not right any
/// more after a change, and up to where nobody has looked yet.
/// </summary>
/// <remarks>A <see cref="ColorScan"/> finds them, mostly on another thread. The text can change meanwhile: what the scan has found then goes with the text, as these do.</remarks>
internal sealed class ColorStates
{
    /// <summary>The lines from one state to the next one.</summary>
    internal const int Distance = 64;

    // More changes than this at once, such as one for each of many carets, forget all that comes after the first one.
    private const int MaxChanges = 64;

    private readonly List<LineState> _items = [default];

    // From where on the states can be wrong, and the line from which on they are right when one of them is as before. It is -1 when all are right.
    private ColorRange _changed = ColorRange.None;

    // What the scan that runs now looks at.
    private ColorRange _scanned = ColorRange.None;
    private bool _isScanning;
    private bool _isScanLost;

    // Whether somebody has been at the end of the text.
    private bool _isComplete;

    /// <summary>Gets whether all of them are right.</summary>
    public bool AreRight => _isComplete && _changed.IsEmpty && !_isScanning;

    /// <summary>Gets the number of states, for a test.</summary>
    internal int Count => _items.Count;

    /// <summary>Forgets all, because it is another text or another colorizer.</summary>
    public void Reset()
    {
        _items.RemoveRange(1, _items.Count - 1);
        (_changed, _scanned, _isScanning, _isScanLost, _isComplete) = (ColorRange.None, ColorRange.None, false, false, false);
    }

    /// <summary>Goes with a change of the text.</summary>
    public void Apply(ReadOnlySpan<TextChange> changes)
    {
        if (changes.Length > MaxChanges)
        {
            var first = int.MaxValue;
            foreach (ref readonly var change in changes)
            {
                first = Math.Min(first, change.FirstLineIndex);
            }

            var kept = FindIndex(first) + 1;
            _items.RemoveRange(kept, _items.Count - kept);
            (_changed, _scanned, _isScanLost, _isComplete) = (ColorRange.None, ColorRange.None, _isScanning, false);
            return;
        }

        foreach (ref readonly var change in changes)
        {
            LineState.Move(_items, change);
            _changed.Move(change);
            _scanned.Move(change);
            if (_isComplete || _isScanning || change.FirstLineIndex < _items[^1].Line)
            {
                _changed.Add(new ColorRange(change.FirstLineIndex, change.FirstLineIndex + change.NewLineCount));
            }
        }
    }

    /// <summary>Finds the last state at or before a line. After a change it can be the one of before.</summary>
    public LineState Find(int line) => _items[FindIndex(line)];

    /// <summary>Begins to look at what is not known yet.</summary>
    /// <returns>Whether there is something.</returns>
    public bool TryBegin(ColorScan scan)
    {
        if (_isScanning || AreRight)
        {
            return false;
        }

        var index = _changed.IsEmpty ? _items.Count - 1 : FindIndex(_changed.First);
        scan.Begin(_items[index], _changed.IsEmpty ? 0 : _changed.End);
        var end = Math.Min(_items.Count, index + 1 + ColorScan.MaxKnown);
        for (var i = index + 1; i < end; i++)
        {
            scan.Known.Add(_items[i]);
        }

        scan.HasMoreKnown = end < _items.Count;
        (_scanned, _changed, _isScanning) = (_changed, ColorRange.None, true);
        return true;
    }

    /// <summary>Takes what a scan has found.</summary>
    /// <returns>The lines whose states can be other ones, or are known now. Those between two of the remembered states are among them also when both are as before.</returns>
    public ColorRange End(ColorScan scan)
    {
        var (rest, isLost) = (_scanned, _isScanLost);
        (_scanned, _isScanning, _isScanLost) = (ColorRange.None, false, false);
        if (isLost)
        {
            return ColorRange.None;
        }

        var (start, found) = (scan.Start.Line, scan.Found);
        var last = found is [.., var item] ? item.Line : start;
        var result = ColorRange.None;
        if (found.Count > 0 || scan.IsAtEnd)
        {
            result = new ColorRange(Math.Max(start, rest.First), scan.IsAtEnd ? ColorRange.ToEnd : last + 1);
        }

        if (found.Count > 0)
        {
            var from = FindIndex(start) + 1;
            var to = FindIndex(last) + 1;
            if (to > from)
            {
                _items.RemoveRange(from, to - from);
            }

            _items.InsertRange(from, found);
        }

        if (scan.IsAtEnd)
        {
            var kept = FindIndex(last) + 1;
            _items.RemoveRange(kept, _items.Count - kept);
            _isComplete = true;
        }
        else if (!scan.HasMet && !rest.IsEmpty)
        {
            // It has not come to a state that is as before.
            _changed.Add(new ColorRange(Math.Max(rest.First, last), Math.Max(rest.End, last)));
        }

        if (!_isComplete && !_changed.IsEmpty && _changed.First >= _items[^1].Line)
        {
            // Nobody has been there, so nothing is wrong.
            _changed = ColorRange.None;
        }

        return result;
    }

    private int FindIndex(int line)
    {
        var (start, end) = (0, _items.Count);
        while (end - start > 1)
        {
            var middle = (start + end) / 2;
            (start, end) = _items[middle].Line <= line ? (middle, end) : (start, middle);
        }

        return start;
    }
}

/// <summary>The state at the start of a line.</summary>
internal readonly record struct LineState(int Line, TextColorState State)
{
    /// <summary>Moves states with the text. Those in lines that have changed go away: only the first line still begins as before.</summary>
    public static void Move(List<LineState> items, in TextChange change)
    {
        if (items.Count == 0 || items[^1].Line <= change.FirstLineIndex)
        {
            return;
        }

        var (first, end, delta) = (change.FirstLineIndex, change.FirstLineIndex + change.OldLineCount, change.LineDelta);
        var (start, last) = (0, items.Count);
        while (start < last)
        {
            var middle = (start + last) / 2;
            (start, last) = items[middle].Line <= first ? (middle + 1, last) : (start, middle);
        }

        var kept = start;
        while (kept < items.Count && items[kept].Line < end)
        {
            kept++;
        }

        items.RemoveRange(start, kept - start);
        if (delta != 0)
        {
            foreach (ref var item in System.Runtime.InteropServices.CollectionsMarshal.AsSpan(items)[start..])
            {
                item = item with { Line = item.Line + delta };
            }
        }
    }
}

/// <summary>Some lines, from the first one up to one that is not among them.</summary>
internal record struct ColorRange(int First, int End)
{
    /// <summary>The end of a range up to the last line. It can still move with the text.</summary>
    public const int ToEnd = int.MaxValue / 2;

    public static ColorRange None => new(-1, -1);

    public readonly bool IsEmpty => First < 0;

    public void Add(ColorRange other) => this = IsEmpty ? other : other.IsEmpty ? this : new ColorRange(Math.Min(First, other.First), Math.Max(End, other.End));

    public void Move(in TextChange change)
    {
        if (!IsEmpty)
        {
            this = new ColorRange(MoveLine(First, change), Math.Max(MoveLine(First, change), MoveLine(End, change)));
        }
    }

    /// <summary>Gets where a line is after a change. One in the middle of it goes to its start.</summary>
    public static int MoveLine(int line, in TextChange change)
        => line <= change.FirstLineIndex ? line : line >= change.FirstLineIndex + change.OldLineCount ? line + change.LineDelta : change.FirstLineIndex;
}

/// <summary>Goes through the lines of a text and remembers some states. It works on a text that does not change, so it can do this on any thread.</summary>
internal sealed class ColorScan
{
    /// <summary>The most states that it takes along.</summary>
    internal const int MaxKnown = 1024;

    private int _firstRight;

    /// <summary>Gets where it begins.</summary>
    public LineState Start { get; private set; }

    /// <summary>Gets the states behind the start that were right before the last changes, in their order.</summary>
    public List<LineState> Known { get; } = [];

    /// <summary>Gets or sets whether there are more of them than it knows.</summary>
    public bool HasMoreKnown { get; set; }

    /// <summary>Gets what it has found, in the order of the lines.</summary>
    public List<LineState> Found { get; } = [];

    /// <summary>Gets whether it has come to the end of the text.</summary>
    public bool IsAtEnd { get; private set; }

    /// <summary>Gets whether it has found a state as it was before, so that all that comes after it is right too.</summary>
    public bool HasMet { get; private set; }

    /// <summary>Prepares the next one.</summary>
    /// <param name="start">Where it begins.</param>
    /// <param name="firstRight">The first line from which on a state that is as before means that all others are too.</param>
    public void Begin(LineState start, int firstRight)
    {
        (Start, _firstRight, HasMoreKnown, IsAtEnd, HasMet) = (start, firstRight, false, false, false);
        Known.Clear();
        Found.Clear();
    }

    /// <summary>Goes with a change of the text that came while it was at work.</summary>
    public void Move(in TextChange change)
    {
        Start = Start with { Line = ColorRange.MoveLine(Start.Line, change) };
        LineState.Move(Found, change);
    }

    /// <summary>Goes through the lines.</summary>
    /// <param name="root">The text.</param>
    /// <param name="colorizer">What knows the language.</param>
    /// <param name="maxLength">After about so many characters it ends.</param>
    /// <param name="mustFind">Whether it goes on beyond them until it has found a state.</param>
    /// <param name="cancel">Says that it is not needed any more. What it has found until then is right.</param>
    public void Run(TextNode? root, ITextColorizer colorizer, int maxLength, bool mustFind, CancellationToken cancel)
    {
        using var reader = new DocumentLineReader(root, Start.Line) { LongestText = EditorColors.LongestLine };
        var (state, last, known, length) = (Start.State, Start.Line, 0, 0L);
        while (reader.MoveNext())
        {
            var line = reader.Line.Index;
            if (line > Start.Line)
            {
                var isKnown = known < Known.Count && Known[known].Line == line;
                if (isKnown || (line - last >= ColorStates.Distance && (known == Known.Count || Known[known].Line - line >= ColorStates.Distance / 2)))
                {
                    Found.Add(new LineState(line, state));
                    last = line;
                    if (isKnown)
                    {
                        if (line >= _firstRight && _firstRight > 0 && Known[known].State == state)
                        {
                            HasMet = true;
                            return;
                        }

                        known++;
                    }

                    if (length > maxLength || (known == Known.Count && HasMoreKnown))
                    {
                        return;
                    }
                }
            }

            if (cancel.IsCancellationRequested || (length > maxLength && !mustFind))
            {
                return;
            }

            length += reader.Line.Length + 1;
            if (reader.Line.Length <= EditorColors.LongestLine)
            {
                state = colorizer.ColorLine(reader.Text, state, default);
            }
        }

        IsAtEnd = true;
    }
}
