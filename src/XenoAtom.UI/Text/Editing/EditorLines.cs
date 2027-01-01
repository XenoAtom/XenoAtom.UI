// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Text;

/// <summary>How the lines of a document look.</summary>
/// <param name="Texts">What makes the glyphs.</param>
/// <param name="Style">The look of the text. Its line height is a whole number of pixels.</param>
/// <param name="MaxWidth">Where a line is wrapped. It is infinite when none is.</param>
/// <param name="Scale">The pixels of a unit.</param>
/// <param name="TabSize">The number of characters from one tab stop to the next one.</param>
/// <param name="IsCode">Whether all lines go from left to right, and a word is a name in code.</param>
internal readonly record struct EditorLinesLook(TextService Texts, ThemeText Style, double MaxWidth, double Scale, int TabSize, bool IsCode)
{
    /// <summary>Gets the side at which the lines stand. Only one that is wrapped knows where the right side is.</summary>
    public TextSide Side { get; init; }

    public bool Wraps => !double.IsPositiveInfinity(MaxWidth);

    public int RowHeight => (int)Math.Round(Style.LineHeight * Scale);
}

/// <summary>A place that stays where it is on the screen while the lines above it get other heights.</summary>
/// <param name="Line">The line.</param>
/// <param name="Part">The part of it.</param>
/// <param name="Offset">The distance from the top of the part.</param>
internal readonly record struct EditorAnchor(int Line, int Part, double Offset);

/// <summary>A line on the screen. A line of the document that is wrapped has several.</summary>
/// <param name="Start">Where it begins in the document.</param>
/// <param name="ShownEnd">The end of what is shown, without the spaces at the end of a row that goes on in the next one.</param>
/// <param name="End">Where the next one begins, or the end of the line.</param>
/// <param name="IsRightToLeft">Whether it goes from right to left.</param>
internal readonly record struct EditorRow(int Start, int ShownEnd, int End, bool IsRightToLeft);

/// <summary>
/// Where the lines of a document are. Only the ones that are seen are read and have glyphs. All others have a height that is known when no line is wrapped, and otherwise
/// an estimate, until somebody sees them. It knows no visual and no caret.
/// </summary>
/// <remarks>
/// <para>All places are in units, from the top left corner of the text. What is folded has no height, so it is at no place.</para>
/// <para>
/// A line of many thousand characters is made of parts, each with glyphs of its own: beside each other, or below each other when lines are wrapped. A part ends at a multiple of
/// <see cref="PartLength"/>, so nobody has to remember anything about a line that is not seen.
/// </para>
/// </remarks>
internal sealed class EditorLines
{
    /// <summary>The length of a part of a long line. The last one is up to twice as long.</summary>
    internal const int PartLength = 4096;

    // Long lines that keep the sizes of their parts while nobody sees them. They are rare.
    private const int MaxLongLines = 64;

    // How many parts of a long line keep their glyphs that are not in view.
    private const int MaxOtherParts = 8;

    // How many lines keep their heights when they are changed at once.
    private const int MaxKeptLines = 64;

    private readonly ItemHeights _heights = new();

    // The lines with glyphs, and long ones that only keep their sizes, in the order of the document.
    private readonly List<EditorLine> _lines = [];
    private readonly Stack<EditorLine> _freeLines = [];
    private readonly Stack<EditorLinePart> _freeParts = [];
    private readonly List<TextSpan> _spans = [];
    private TextNode? _root;
    private EditorLinesLook _look;

    // The look and the width of the editor before a hot reload. Without the width, a view that is scrolled to the side would jump.
    private (EditorLinesLook Look, double Width)? _before;
    private ThemeText _measured;
    private TextLayoutOptions? _options;
    private (int Position, string Text) _composition = (0, "");

    // The line that has given the width, or -1 when nobody knows it.
    private int _widest = -1;

    // The lines whose glyphs are in view, or were asked for around it.
    private (int First, int Last) _shown = (0, -1);

    /// <summary>Gets the colors of the text. The glyphs have only their numbers.</summary>
    public SpanColors Colors { get; } = new();

    /// <summary>Gets or sets what gives a part of a line its colors, or <see langword="null"/>. It adds them to the list, in their order.</summary>
    public Action<EditorLine, EditorLinePart, List<TextSpan>>? FindColors { get; set; }

    /// <summary>Gets or sets what tells how much room there is below a line, in units, or <see langword="null"/>.</summary>
    public Func<int, double>? GetSpaceBelow { get; set; }

    public EditorLinesLook Look => _look;

    /// <summary>Gets the number of lines of the document.</summary>
    public int Count => _heights.Count;

    /// <summary>Gets the height of a row.</summary>
    public double RowHeight => _look.RowHeight / _look.Scale;

    /// <summary>Gets the height of a row in the look that comes next. It is known from <see cref="Measure"/> on, when the look still waits for the width of the margins.</summary>
    public double NextRowHeight => _measured.LineHeight;

    /// <summary>Gets the width of a digit.</summary>
    public double CharacterWidth { get; private set; }

    /// <summary>Gets the height of all lines.</summary>
    public double Height => _heights.Total / _look.Scale;

    /// <summary>Gets the width of the widest line that somebody has seen. When that line changes, it is the one of the widest line that is known still.</summary>
    public double Width { get; private set; }

    /// <summary>Gets a number that changes when a line that has glyphs gets other ones, or another place.</summary>
    public int Version { get; private set; }

    /// <summary>Gets the number of parts that got glyphs, for a test.</summary>
    internal long MadeCount { get; private set; }

    /// <summary>Gets the lines that are shown, in the order of the document. A line that is folded is not among them.</summary>
    public ReadOnlySpan<EditorLine> Shown => GetLines(_shown.First, _shown.Last);

    /// <summary>Gets all lines about which something is remembered, in the order of the document.</summary>
    public ReadOnlySpan<EditorLine> Kept => CollectionsMarshal.AsSpan(_lines);

    // ---- What is shown

    /// <summary>Sets how the lines look. When this is another look, nothing is known about their sizes any more.</summary>
    /// <returns>Whether it is another one.</returns>
    public bool SetLook(in EditorLinesLook look)
    {
        if (look == _look)
        {
            return false;
        }

        _look = look;
        Measure(look.Texts, look.Style);
        _options = look.Texts.GetOptions(look.Style, look.MaxWidth, new TextRules { Side = look.Side, Wrapping = look.Wraps ? TextWrapping.Wrap : TextWrapping.NoWrap }) with
        {
            TabWidth = look.TabSize * CharacterWidth,
            Direction = look.IsCode ? TextDirection.LeftToRight : TextDirection.Automatic,
        };
        Reset();
        UseBefore();
        return true;
    }

    /// <summary>Takes over the width of the lines that somebody has seen in another editor with the same text, as soon as they look the same here.</summary>
    public void TakeOver(EditorLines before)
    {
        _before = (before._look, before.Width);
        UseBefore();
    }

    private void UseBefore()
    {
        if (_before is var (look, width) && look == _look)
        {
            Width = Math.Max(Width, width);
            _before = null;
        }
    }

    /// <summary>Finds out how wide a character is, before the width of the lines is known.</summary>
    public void Measure(TextService texts, in ThemeText style)
    {
        if (_measured != style || CharacterWidth == 0)
        {
            _measured = style;
            CharacterWidth = texts.Measure(new TextParts("0000000000", style)) / 10;
        }
    }

    /// <summary>Shows another text.</summary>
    public void Load(TextNode? root)
    {
        _root = root;
        _composition = (0, "");
        Reset();
    }

    /// <summary>Follows the changes of the text.</summary>
    /// <param name="root">The text now.</param>
    /// <param name="changes">What has changed since the last call, one after the other.</param>
    public void Apply(TextNode? root, ReadOnlySpan<TextChange> changes)
    {
        _root = root;
        foreach (ref readonly var change in changes)
        {
            Apply(change);
        }

        if (!changes.IsEmpty)
        {
            Version++;
        }
    }

    /// <summary>Makes the glyphs of some lines again before they are shown the next time, because they have other colors or another space below them.</summary>
    public void Invalidate(int first, int count)
    {
        for (var i = FindLine(first); i < _lines.Count && _lines[i].Index < first + (long)count; i++)
        {
            _lines[i].IsOld = true;
        }

        Version++;
    }

    /// <summary>Forgets the height of a line, because there is another space below it. A line that is hidden stays so.</summary>
    public void ForgetHeight(int line)
    {
        if (!IsHidden(line))
        {
            _heights.Remove(line, 1);
            _heights.Insert(line, 1);
        }

        Invalidate(line, 1);
    }

    /// <summary>Adds the space below a line to its height while that is an estimate. A line that was shown has it already.</summary>
    public void KeepSpaceBelow(int line)
    {
        if (!_heights.IsKnown(line) && _heights.Set(line, _heights.Estimate + (int)Math.Round((GetSpaceBelow?.Invoke(line) ?? 0) * _look.Scale)))
        {
            Version++;
        }
    }

    /// <summary>Shows a text that is not in the document, at the place where an input method writes.</summary>
    /// <param name="position">The place in the document.</param>
    /// <param name="text">The text, or an empty one.</param>
    public void Compose(int position, string text)
    {
        if (_composition == (position, text) || (text.Length == 0 && _composition.Text.Length == 0))
        {
            return;
        }

        InvalidateComposition();
        _composition = (position, text);
        InvalidateComposition();

        void InvalidateComposition()
        {
            if (_composition.Text.Length > 0)
            {
                Invalidate(GetLineIndex(_composition.Position), 1);
            }
        }
    }

    /// <summary>Hides lines, or shows them again.</summary>
    public void SetHidden(int first, int count, bool isHidden)
    {
        _heights.Remove(first, count);
        if (isHidden)
        {
            _heights.Insert(first, count, height: 0);
            for (var place = FindLine(first); place < _lines.Count && _lines[place].Index < first + count;)
            {
                Free(_lines[place]);
                _lines.RemoveAt(place);
            }
        }
        else
        {
            _heights.Insert(first, count);
        }

        Invalidate(first, count);
    }

    /// <summary>Makes the glyphs of all lines around a place, and forgets those of the others.</summary>
    /// <param name="anchor">The place. It stays where it is, and what is above it can get another height.</param>
    /// <param name="above">How far it goes above the place.</param>
    /// <param name="below">How far it goes below the place.</param>
    /// <param name="left">From where on a long line is seen.</param>
    /// <param name="right">Up to where a long line is seen.</param>
    public void Show(in EditorAnchor anchor, double above, double below, double left, double right)
    {
        // From the anchor to the end, and then back to the start. So what is above can grow without moving what is below.
        var (first, last) = (anchor.Line, anchor.Line);
        ShowLine(first, anchor, above, below, left, right);
        for (var next = first; TryGetNext(next, out next) && GetTop(next) < GetPlace(anchor) + below;)
        {
            ShowLine(next, anchor, above, below, left, right);
            last = next;
        }

        for (var next = first; TryGetPrevious(next, out next) && GetTop(next) + GetHeight(next) > GetPlace(anchor) - above;)
        {
            ShowLine(next, anchor, above, below, left, right);
            first = next;
        }

        Release(first, last);
        if (_shown != (first, last))
        {
            _shown = (first, last);
            Version++;
        }
    }

    /// <summary>Makes the estimate for the lines that nobody has seen better. Their places change, so whoever shows some keeps an anchor.</summary>
    public void Improve()
    {
        if (_look.Wraps)
        {
            _heights.Improve();
        }
    }

    // ---- Places from top to bottom

    /// <summary>Gets the top of a line. After the last one it is the end.</summary>
    public double GetTop(int line) => _heights.GetTop(line) / _look.Scale;

    /// <summary>Gets the height of a line with the space below it, or 0 when it is hidden.</summary>
    public double GetHeight(int line) => _heights.GetHeight(line) / _look.Scale;

    public bool IsHidden(int line) => _heights.GetHeight(line) == 0;

    /// <summary>Finds the line at a distance from the top. Above and below the text it is the first and the last one.</summary>
    /// <remarks>A place that was calculated can be a very small part of a pixel before the line that begins there.</remarks>
    public int FindLineAt(double y)
    {
        var line = _heights.Find((long)Math.Floor((Math.Max(0, y) * _look.Scale) + .001));
        return IsHidden(line) && TryGetPrevious(line, out var shown) ? shown : line;
    }

    /// <summary>Gets what is at a distance from the top.</summary>
    public EditorAnchor GetAnchor(double y)
    {
        var index = FindLineAt(y);
        var top = GetTop(index);
        if (!_look.Wraps || Find(index) is not { IsLong: true } line)
        {
            return new EditorAnchor(index, 0, y - top);
        }

        var part = line.FindPart(y - top, out var before);
        return new EditorAnchor(index, part, y - top - before);
    }

    /// <summary>Gets how far an anchor is from the top now.</summary>
    public double GetPlace(in EditorAnchor anchor)
    {
        var top = GetTop(Math.Min(anchor.Line, Count)) + anchor.Offset;
        return anchor.Part > 0 && Find(anchor.Line) is { IsLong: true } line ? top + line.GetPlace(Math.Min(anchor.Part, line.PartCount)) : top;
    }

    /// <summary>Gets where an anchor is after some changes of the text.</summary>
    public static EditorAnchor Move(EditorAnchor anchor, ReadOnlySpan<TextChange> changes)
    {
        foreach (ref readonly var change in changes)
        {
            if (anchor.Line >= change.FirstLineIndex + change.OldLineCount)
            {
                anchor = anchor with { Line = anchor.Line + change.LineDelta };
            }
            else if (anchor.Line >= change.FirstLineIndex + change.NewLineCount)
            {
                anchor = new EditorAnchor(change.FirstLineIndex + change.NewLineCount - 1, 0, 0);
            }
        }

        return anchor;
    }

    /// <summary>Gets the next line that is not hidden.</summary>
    public bool TryGetNext(int line, out int next)
    {
        next = line + 1;
        if (next < Count && IsHidden(next))
        {
            // What has no height is at no place, so this is the first one that has some.
            var place = _heights.GetTop(next);
            next = place < _heights.Total ? _heights.Find(place) : Count;
        }

        return next < Count;
    }

    /// <summary>Gets the line before that is not hidden.</summary>
    public bool TryGetPrevious(int line, out int previous)
    {
        previous = line - 1;
        if (previous >= 0 && IsHidden(previous))
        {
            var place = _heights.GetTop(previous);
            previous = place > 0 ? _heights.Find(place - 1) : -1;
        }

        return previous >= 0;
    }

    // ---- Places in the text

    /// <summary>Gets the line of a place in the document.</summary>
    public int GetLineIndex(int position) => _root is null ? 0 : TextNode.GetLineIndex(_root, position);

    /// <summary>Gets a caret, without a width.</summary>
    public RectF64 GetCaret(TextPosition position)
    {
        var part = GetPart(position, out var line, out var local);
        return part.Layout.GetCaret(local).Offset(GetOffset(line, part));
    }

    /// <summary>Gets the caret in the text of an input method.</summary>
    /// <param name="index">The place in its text.</param>
    public RectF64 GetComposedCaret(int index)
    {
        var part = GetPart(new TextPosition(_composition.Position), out var line, out var local);
        return part.Layout.GetCaret(new TextPosition(local.Index + index) { IsAfterPrevious = index > 0 }).Offset(GetOffset(line, part));
    }

    /// <summary>Gets the row of a caret.</summary>
    public EditorRow GetRow(TextPosition position)
    {
        var part = GetPart(position, out var line, out var local);
        ref readonly var row = ref part.Layout.Lines[part.Layout.GetLineIndex(local)];
        if (!_look.Wraps)
        {
            // Its parts are one row.
            return new EditorRow(line.Start, line.Start + line.Length, line.Start + line.Length, row.IsRightToLeft);
        }

        return new EditorRow(ToDocument(line, part, row.Range.Start), ToDocument(line, part, row.ShownEnd), ToDocument(line, part, row.Range.End), row.IsRightToLeft);
    }

    /// <summary>Finds what is at a point. Its places are those of the document.</summary>
    public (TextPosition Position, TextRange Character, bool IsInside) HitTest(PointF64 point)
    {
        var index = FindLineAt(point.Y);
        var line = GetLine(index);
        var top = GetTop(index);
        var number = line.IsLong ? line.FindPart(_look.Wraps ? point.Y - top : point.X, out _) : 0;
        var part = GetPart(line, number);
        if (line.IsLong && !_look.Wraps && line.FindPart(point.X, out _) is var again && again != number)
        {
            // The part was wider or narrower than it was expected.
            part = GetPart(line, again);
        }

        var offset = GetOffset(line, part);

        // The space below a line belongs to its last row.
        var y = Math.Clamp(point.Y - offset.Height, 0, Math.Max(0, part.Layout.Height - .01));
        var hit = part.Layout.HitTest(new PointF64(point.X - offset.Width, y));
        var isInside = hit.IsInside && point.Y >= top && point.Y < offset.Height + part.Layout.Height;
        return (hit.Position with { Index = ToDocument(line, part, hit.Position.Index) }, new TextRange(ToDocument(line, part, hit.Character.Start), ToDocument(line, part, hit.Character.End)), isInside);
    }

    /// <summary>Gets the place one character to a side of the screen. At the end of a line it is in the next one.</summary>
    public TextPosition GetPositionBeside(TextPosition position, bool toRight)
    {
        var part = GetPart(position, out var line, out var local);
        var isForward = toRight != part.Layout.Lines[part.Layout.GetLineIndex(local)].IsRightToLeft;
        if (line.IsLong)
        {
            // Between two parts, the one to which it goes knows the character.
            var index = position.Index - line.Start;
            if (isForward && index == part.Start + part.Length && part.Number + 1 < line.PartCount)
            {
                part = GetPart(line, part.Number + 1);
                local = default;
            }
            else if (!isForward && index == part.Start && part.Number > 0)
            {
                part = GetPart(line, part.Number - 1);
                local = new TextPosition(part.Length) { IsAfterPrevious = true };
            }
        }

        var next = toRight ? part.Layout.GetPositionRightOf(local) : part.Layout.GetPositionLeftOf(local);
        if (next.Index != local.Index || (next != local && part.Layout.GetCaret(next) != part.Layout.GetCaret(local)))
        {
            return next with { Index = ToDocument(line, part, next.Index) };
        }

        if (isForward)
        {
            return TryGetNext(line.Index, out var below) ? new TextPosition(TextNode.GetLineStart(_root!, below)) : new TextPosition(TextNode.GetLength(_root));
        }

        return TryGetPrevious(line.Index, out var above) ? AtEnd(TextNode.GetLine(_root, above)) : new TextPosition(0);
    }

    /// <summary>Gets the end of a line as the place of a caret, which stands at the last character.</summary>
    public static TextPosition AtEnd(in DocumentLine line) => new(line.End) { IsAfterPrevious = line.Length > 0 };

    /// <summary>Gets the word at a place, or what is between two words. It is never longer than a line.</summary>
    public TextRange GetWord(int position)
    {
        var part = GetPart(new TextPosition(position), out var line, out var local);
        var word = new EditorWords(part.Layout, _look.IsCode).GetWord(Math.Min(local.Index, part.Layout.Text.Length));
        return new TextRange(ToDocument(line, part, word.Start), ToDocument(line, part, word.End));
    }

    /// <summary>Finds the end of a move by word. At the end of a line it goes to the first word of the next one, and at the start of a line to the end of the one before.</summary>
    /// <param name="position">Where it begins.</param>
    /// <param name="isForward">Whether it goes to the end of the text.</param>
    /// <param name="stopsAtWordEnd">Whether it stops at the end of a word, and not at the start of the next one as on Windows.</param>
    public int FindWord(int position, bool isForward, bool stopsAtWordEnd)
    {
        var line = TextNode.GetLine(_root, GetLineIndex(position));
        if (!isForward && position == line.Start)
        {
            return TryGetPrevious(line.Index, out var above) ? TextNode.GetLine(_root, above).End : 0;
        }

        if (isForward && position >= line.End)
        {
            if (!TryGetNext(line.Index, out var below))
            {
                return TextNode.GetLength(_root);
            }

            position = TextNode.GetLineStart(_root!, below);
            if (!stopsAtWordEnd)
            {
                var next = GetPart(new TextPosition(position), out _, out _).Layout.Text;
                return position + next.Length - next.TrimStart(" \t").Length;
            }
        }

        var part = GetPart(new TextPosition(position) { IsAfterPrevious = !isForward }, out var shown, out var local);
        return ToDocument(shown, part, WordMove.Find(new EditorWords(part.Layout, _look.IsCode), local.Index, isForward, stopsAtWordEnd));
    }

    /// <summary>Gets the areas of a part of the text in one part of a line, from the top left corner of all lines.</summary>
    /// <param name="line">The line.</param>
    /// <param name="part">The part of it.</param>
    /// <param name="range">What is asked for, in the document.</param>
    /// <param name="areas">Gets the areas. It becomes larger when there are more.</param>
    /// <returns>How many there are.</returns>
    public int GetAreas(EditorLine line, EditorLinePart part, TextRange range, ref PooledBuffer<RectF64> areas)
    {
        var (start, end) = (part.Start, part.Start + part.Length);
        var local = new TextRange(Math.Clamp(range.Start - line.Start, start, end), Math.Clamp(range.End - line.Start, start, end));
        return local.Length <= 0 ? 0 : GetSeenAreas(line, part, new TextRange(ToSeen(part, local.Start - start), ToSeen(part, local.End - start)), ref areas);
    }

    /// <summary>Gets the areas of a part of the text of an input method.</summary>
    public int GetComposedAreas(TextRange range, ref PooledBuffer<RectF64> areas)
    {
        var part = GetPart(new TextPosition(_composition.Position), out var line, out var local);
        return GetSeenAreas(line, part, new TextRange(local.Index + range.Start, local.Index + range.End), ref areas);
    }

    private int GetSeenAreas(EditorLine line, EditorLinePart part, TextRange seen, ref PooledBuffer<RectF64> areas)
    {
        var count = part.Layout.GetSelection(seen, areas.Span);
        if (count > areas.Length)
        {
            areas.Rent(count);
            count = part.Layout.GetSelection(seen, areas.Span);
        }

        var offset = GetOffset(line, part);
        foreach (ref var area in areas.Span[..count])
        {
            area = area.Offset(offset);
        }

        return count;
    }

    /// <summary>Gets where the glyphs of a part are.</summary>
    public SizeF64 GetOffset(EditorLine line, EditorLinePart part)
    {
        var before = part.Number == 0 ? 0 : line.GetPlace(part.Number);
        return _look.Wraps ? new SizeF64(0, GetTop(line.Index) + before) : new SizeF64(before - part.Left, GetTop(line.Index));
    }

    // ---- Glyphs

    /// <summary>Gets a line. It has no glyphs yet when nobody has seen it.</summary>
    public EditorLine GetLine(int index)
    {
        var place = FindLine(index);
        if (place < _lines.Count && _lines[place].Index == index)
        {
            var found = _lines[place];
            if (found.IsOld)
            {
                Forget(found);
                Fill(found, index);
            }

            return found;
        }

        var line = _freeLines.TryPop(out var free) ? free : new EditorLine();
        line.Width = 0;
        Fill(line, index);
        _lines.Insert(place, line);
        return line;
    }

    /// <summary>Gets the glyphs of what an app says behind a line. They look as the text does, and are kept by the note.</summary>
    public ReusableTextLayout GetLayoutOf(PlacedNote note)
    {
        if (note.LineLayout is var (style, made) && style == _look.Style)
        {
            return made;
        }

        var text = note.Note.LineText!;
        using var buffer = new PooledBuffer<char>(text.Length);
        text.CopyTo(buffer.Span);
        ShowControls(buffer.Span);
        var layout = note.LineLayout?.Layout ?? new ReusableTextLayout();
        _look.Texts.Build(new TextParts(buffer.Span, _look.Style), _look.Texts.GetOptions(_look.Style, double.PositiveInfinity, new TextRules { Wrapping = TextWrapping.NoWrap }), layout);
        note.LineLayout = (_look.Style, layout);
        return layout;
    }

    /// <summary>Gets a part of a line with its glyphs.</summary>
    public EditorLinePart GetPart(EditorLine line, int number)
    {
        var parts = line.PartList;
        var place = 0;
        while (place < parts.Count && parts[place].Number < number)
        {
            place++;
        }

        if (place < parts.Count && parts[place].Number == number)
        {
            return parts[place];
        }

        var part = _freeParts.TryPop(out var free) ? free : new EditorLinePart();
        var start = GetPartStart(line, number);
        (part.Number, part.Start, part.Length) = (number, start, GetPartStart(line, number + 1) - start);
        MakeGlyphs(line, part);
        parts.Insert(place, part);
        Version++;

        // The width of a layout does not count the spaces at its end. Somebody who writes one wants to see it, and the next part stands behind them. From right to left they are before
        // the left edge.
        var layout = part.Layout;
        var isBesideOthers = line.IsLong && !_look.Wraps;
        var end = isBesideOthers || (number + 1 == line.PartCount && layout.Text is [.., ' ' or '\t']) ? layout.GetCaret(new TextPosition(layout.Text.Length) { IsAfterPrevious = true }).Left : 0;
        part.Left = isBesideOthers ? Math.Min(0, end) : 0;
        var width = Math.Max(layout.Width, end) - part.Left;
        if (line.IsLong)
        {
            line.SetSize(number, _look.Wraps ? layout.Height : width);
        }

        if (_look.Wraps)
        {
            SetHeight(line, line.IsLong ? line.GetPlace(line.PartCount) : layout.Height);
        }
        else
        {
            SetHeight(line, RowHeight);
        }

        line.Width = isBesideOthers ? line.GetPlace(line.PartCount) : width;
        UseWidth(line);
        return part;
    }

    private EditorLinePart GetPart(TextPosition position, out EditorLine line, out TextPosition local)
    {
        line = GetLine(GetLineIndex(position.Index));

        // A place between \r and \n is the end of the line.
        var index = Math.Min(position.Index - line.Start, line.Length);
        var number = 0;
        if (line.IsLong)
        {
            number = Math.Min(index / PartLength, line.PartCount - 1);

            // A part begins a bit sooner when a character would be cut otherwise.
            number += number + 1 < line.PartCount && index >= GetPartStart(line, number + 1) ? 1 : 0;
            number -= number > 0 && index < GetPartStart(line, number) ? 1 : 0;
            number -= number > 0 && position.IsAfterPrevious && index == GetPartStart(line, number) ? 1 : 0;
        }

        var part = GetPart(line, number);
        local = position with { Index = ToSeen(part, index - part.Start) };
        return part;
    }

    /// <summary>Gets where a part of a line begins. It never cuts a character.</summary>
    private int GetPartStart(EditorLine line, int number)
        => number == 0 ? 0 : number >= line.PartCount ? line.Length : TextCharacters.FindStart(new TextOfNode(_root), line.Start + (number * PartLength)) - line.Start;

    private void MakeGlyphs(EditorLine line, EditorLinePart part)
    {
        var start = line.Start + part.Start;
        var composed = _composition.Text.Length > 0 && line.HasComposition && part.HasPlace(_composition.Position - line.Start, isLast: part.Number + 1 == line.PartCount) ? _composition.Text : "";
        part.Composed = new TextRange(_composition.Position - start, _composition.Position - start + composed.Length);
        part.Composed = composed.Length > 0 ? part.Composed : default;
        using var buffer = new PooledBuffer<char>(part.Length + composed.Length);
        var text = buffer.Span;
        if (_root is { } root && part.Length > 0)
        {
            var before = composed.Length > 0 ? part.Composed.Start : part.Length;
            TextNode.CopyTo(root, start, text[..before]);
            composed.CopyTo(text[before..]);
            TextNode.CopyTo(root, start + before, text[(before + composed.Length)..]);
        }
        else
        {
            composed.CopyTo(text);
        }

        ShowControls(text);
        _spans.Clear();
        if (FindColors is { } find)
        {
            find(line, part, _spans);
            if (composed.Length > 0)
            {
                MakeRoom(part.Composed);
            }
        }

        _look.Texts.Build(new TextParts(text, _look.Style) { Spans = _spans.Count > 0 ? _spans : null, Colors = Colors }, _options!, part.Layout);
        MadeCount++;
    }

    /// <summary>Moves the colors behind the text of an input method.</summary>
    private void MakeRoom(TextRange composed)
    {
        for (var i = _spans.Count - 1; i >= 0; i--)
        {
            var span = _spans[i];
            if (span.Start >= composed.Start)
            {
                _spans[i] = span with { Start = span.Start + composed.Length };
            }
            else if (span.Start + span.Length > composed.Start)
            {
                _spans[i] = span with { Length = span.Length + composed.Length };
            }
        }
    }

    /// <summary>
    /// Puts signs for the characters that have none. The text library would end a line at some of them, and those that turn the direction around can show another code than the one that
    /// runs. Each sign is one character, so all places stay.
    /// </summary>
    private void ShowControls(Span<char> text)
    {
        foreach (ref var c in text)
        {
            if (c is >= ' ' and < '\x7F' or '\t')
            {
                continue;
            }

            c = _look.IsCode && VisibleText.IsDirection(c) ? '\uFFFD' : VisibleText.GetSign(c);
        }
    }

    private void ShowLine(int index, in EditorAnchor anchor, double above, double below, double left, double right)
    {
        var line = GetLine(index);
        if (!line.IsLong)
        {
            GetPart(line, 0);
            return;
        }

        // The parts that are seen, and one part in any case: a line has the height of a row then.
        var origin = GetPlace(anchor) - GetTop(index);
        var (from, to) = _look.Wraps ? (origin - above, origin + below) : (left, right);
        var first = line.FindPart(from, out var place);
        var end = first;
        for (; end < line.PartCount && (end == first || place < to); end++)
        {
            GetPart(line, end);
            place = line.GetPlace(end + 1);
        }

        // Some others stay, such as the one with the caret, which is asked for in each frame.
        var parts = line.PartList;
        if (parts.Count - (end - first) > MaxOtherParts)
        {
            for (var i = parts.Count - 1; i >= 0; i--)
            {
                if (parts[i].Number < first || parts[i].Number >= end)
                {
                    _freeParts.Push(parts[i]);
                    parts.RemoveAt(i);
                }
            }
        }
    }

    private void UseWidth(EditorLine line)
    {
        if (line.Width > Width)
        {
            (Width, _widest) = (line.Width, line.Index);
        }
    }

    // ---- Changes

    private void Reset()
    {
        foreach (var line in _lines)
        {
            Free(line);
        }

        _lines.Clear();
        (Width, _widest) = (0, -1);
        _shown = (0, -1);
        _heights.Reset(TextNode.GetLineCount(_root), Math.Max(1, _look.RowHeight));
        Version++;
    }

    private void Apply(in TextChange change)
    {
        // The first and the last line of the change stay what they were for the heights, as far as there are so many.
        // Of a large change, nobody has seen most lines.
        var kept = Math.Min(change.OldLineCount, change.NewLineCount);
        kept = kept > MaxKeptLines ? 0 : kept;
        _heights.Remove(change.FirstLineIndex + kept, change.OldLineCount - kept);
        _heights.Insert(change.FirstLineIndex + kept, change.NewLineCount - kept);
        for (var i = change.FirstLineIndex; i < change.FirstLineIndex + kept; i++)
        {
            if (_heights.GetHeight(i) == 0)
            {
                // Nobody writes into what cannot be seen.
                _heights.Remove(i, 1);
                _heights.Insert(i, 1);
            }
        }

        var place = FindLine(change.FirstLineIndex);
        while (place < _lines.Count && _lines[place] is var line && line.Index < change.FirstLineIndex + change.OldLineCount)
        {
            if (line.Index < change.FirstLineIndex + kept)
            {
                // It has its glyphs until it is asked for again. A long line keeps the sizes of its parts.
                (line.IsOld, line.Width) = (true, 0);
                var start = change.Start - line.Start;
                if (line.Index == change.FirstLineIndex && change is { OldLineCount: 1, NewLineCount: 1 })
                {
                    line.Colors.Move(start, change.OldLength, change.NewLength);
                }
                else
                {
                    line.Colors.Move(Math.Max(0, start), line.Length, 0);
                }

                place++;
            }
            else
            {
                Free(line);
                _lines.RemoveAt(place);
            }
        }

        for (; place < _lines.Count; place++)
        {
            _lines[place].Index += change.LineDelta;
            _lines[place].Start += change.LengthDelta;
        }

        if (_widest >= change.FirstLineIndex + change.OldLineCount)
        {
            _widest += change.LineDelta;
        }
        else if (_widest >= change.FirstLineIndex)
        {
            (Width, _widest) = (0, -1);
            foreach (var line in _lines)
            {
                UseWidth(line);
            }
        }

        if (_composition.Text.Length > 0)
        {
            _composition.Position = change.Move(_composition.Position, staysBefore: false);
        }
    }

    private void SetHeight(EditorLine line, double height)
    {
        height += GetSpaceBelow?.Invoke(line.Index) ?? 0;
        var pixels = (int)Math.Max(1, Math.Round(height * _look.Scale));
        if (_heights.GetHeight(line.Index) != 0 && _heights.Set(line.Index, pixels))
        {
            Version++;
        }
    }

    private void Fill(EditorLine line, int index)
    {
        var place = TextNode.GetLine(_root, index);
        (line.Index, line.Start, line.Length, line.IsOld) = (index, place.Start, place.Length, false);
        line.HasComposition = _composition.Text.Length > 0 && _composition.Position >= place.Start && _composition.Position <= place.End;
        line.SetPartCount(Math.Max(1, place.Length / PartLength), _look.Wraps ? EstimatePart() : PartLength * CharacterWidth);

        // About as many rows as the characters of a part need.
        double EstimatePart() => Math.Ceiling(PartLength * CharacterWidth / Math.Max(_look.MaxWidth, CharacterWidth)) * RowHeight;
    }

    /// <summary>Forgets the lines before and after those that are shown.</summary>
    private void Release(int first, int last)
    {
        var longCount = 0;
        for (var i = _lines.Count - 1; i >= 0; i--)
        {
            var line = _lines[i];
            if (line.Index >= first && line.Index <= last)
            {
                continue;
            }

            if (line.IsLong && ++longCount <= MaxLongLines)
            {
                Forget(line);
                continue;
            }

            Free(line);
            _lines.RemoveAt(i);
        }
    }

    private void Forget(EditorLine line)
    {
        foreach (var part in line.PartList)
        {
            _freeParts.Push(part);
        }

        line.PartList.Clear();
    }

    private void Free(EditorLine line)
    {
        Forget(line);
        line.SetPartCount(0, 0);
        line.Colors.Clear();
        _freeLines.Push(line);
    }

    /// <summary>Gets a line about which something is remembered.</summary>
    public EditorLine? Find(int index)
    {
        var place = FindLine(index);
        return place < _lines.Count && _lines[place].Index == index ? _lines[place] : null;
    }

    /// <summary>Gets the line before another one, when something is remembered about it.</summary>
    public EditorLine? FindBefore(EditorLine line) => Find(line.Index - 1);

    /// <summary>Finds the place of the first line in the list that is not before another one.</summary>
    private int FindLine(int index)
    {
        var (start, end) = (0, _lines.Count);
        while (start < end)
        {
            var middle = (start + end) / 2;
            (start, end) = _lines[middle].Index < index ? (middle + 1, end) : (start, middle);
        }

        return start;
    }

    private ReadOnlySpan<EditorLine> GetLines(int first, int last)
    {
        var (start, end) = (FindLine(first), FindLine(last + 1));
        return CollectionsMarshal.AsSpan(_lines)[start..end];
    }

    private int ToDocument(EditorLine line, EditorLinePart part, int seen)
    {
        var composed = part.Composed;
        var index = seen <= composed.Start || composed.Length == 0 ? seen : Math.Max(composed.Start, seen - composed.Length);
        return line.Start + part.Start + index;
    }

    /// <summary>Gets the place in the glyphs of a place in a part. The place at which an input method writes is before its text.</summary>
    private static int ToSeen(EditorLinePart part, int index) => index > part.Composed.Start && part.Composed.Length > 0 ? index + part.Composed.Length : index;
}

/// <summary>A line of the document that has glyphs. Its memory goes to the next one.</summary>
internal sealed class EditorLine
{
    // The sizes of the parts of a long line, as far as somebody has seen them. Otherwise they are 0.
    private double[] _sizes = [];
    private double _estimate;

    public List<EditorLinePart> PartList { get; } = [];

    /// <summary>Gets the parts that have glyphs, in their order.</summary>
    public ReadOnlySpan<EditorLinePart> Parts => CollectionsMarshal.AsSpan(PartList);

    public LineColors Colors { get; } = new();

    /// <summary>Gets or sets the number of the line.</summary>
    public int Index { get; set; }

    /// <summary>Gets or sets where it begins in the document.</summary>
    public int Start { get; set; }

    /// <summary>Gets or sets its length without the line break.</summary>
    public int Length { get; set; }

    public int PartCount { get; private set; }

    public bool IsLong => PartCount > 1;

    /// <summary>Gets or sets how wide it was when its glyphs were made last, or 0.</summary>
    public double Width { get; set; }

    /// <summary>Gets or sets whether its glyphs are those of another text.</summary>
    public bool IsOld { get; set; }

    /// <summary>Gets or sets whether an input method writes in it.</summary>
    public bool HasComposition { get; set; }

    public void SetPartCount(int count, double estimate)
    {
        if (count > 1)
        {
            // An edit changes a few parts. What is known about the others is still about right.
            if (_sizes.Length < count)
            {
                Array.Resize(ref _sizes, Math.Max(count, 16));
            }

            if (estimate != _estimate || PartCount <= 1)
            {
                Array.Clear(_sizes);
            }

            _sizes.AsSpan(count).Clear();
        }

        (PartCount, _estimate) = (count, estimate);
    }

    public void SetSize(int part, double size) => _sizes[part] = size;

    /// <summary>Gets where a part begins, from the start of the line. After the last one it is the end.</summary>
    public double GetPlace(int part)
    {
        var place = 0.0;
        for (var i = 0; i < part; i++)
        {
            place += GetSize(i);
        }

        return place;
    }

    /// <summary>Finds the part at a place.</summary>
    /// <param name="place">The place, from the start of the line. Before and after the line it is the first and the last part.</param>
    /// <param name="start">Where the part begins.</param>
    public int FindPart(double place, out double start)
    {
        start = 0;
        for (var i = 0; ; i++)
        {
            var size = GetSize(i);
            if (i == PartCount - 1 || place < start + size)
            {
                return i;
            }

            start += size;
        }
    }

    private double GetSize(int part) => _sizes[part] > 0 ? _sizes[part] : part == PartCount - 1 ? _estimate * (Length - (part * EditorLines.PartLength)) / EditorLines.PartLength : _estimate;
}

/// <summary>A part of a line with its glyphs. A line of usual length has one.</summary>
internal sealed class EditorLinePart
{
    public ReusableTextLayout Layout { get; } = new();

    public int Number { get; set; }

    /// <summary>Gets or sets where it begins in the line.</summary>
    public int Start { get; set; }

    /// <summary>Gets or sets the number of its characters in the document.</summary>
    public int Length { get; set; }

    /// <summary>Gets or sets where it begins at the left in its glyphs. It is negative when text from right to left ends with spaces, and other parts are beside it.</summary>
    public double Left { get; set; }

    /// <summary>Gets or sets where the text of an input method is in the glyphs.</summary>
    public TextRange Composed { get; set; }

    /// <summary>Gets whether a place in the line belongs to this part.</summary>
    public bool HasPlace(int index, bool isLast) => index >= Start && (index < Start + Length || (isLast && index == Start + Length));
}

/// <summary>A text that a tree has.</summary>
internal readonly struct TextOfNode(TextNode? root) : ICharacterSource
{
    public int Length => TextNode.GetLength(root);

    public void CopyTo(int start, Span<char> destination)
    {
        if (!destination.IsEmpty)
        {
            TextNode.CopyTo(root!, start, destination);
        }
    }
}

/// <summary>The words of a line. In code, a word is a name: <c>line.Start</c> has two, and <c>first_line</c> is one.</summary>
internal readonly struct EditorWords(ReusableTextLayout layout, bool isCode) : IWordSource
{
    public ReadOnlySpan<char> Text => layout.Text;

    public TextRange GetWord(int index)
    {
        var text = layout.Text;
        if (!isCode || index >= text.Length || GetKind(text[index]) is not (>= 0 and var kind))
        {
            return layout.GetWord(index);
        }

        var (start, end) = (index, index + 1);
        while (start > 0 && GetKind(text[start - 1]) == kind)
        {
            start--;
        }

        while (end < text.Length && GetKind(text[end]) == kind)
        {
            end++;
        }

        return new TextRange(start, end);
    }

    // Other scripts have rules of their own.
    private static int GetKind(char c) => c >= '\u0300' ? -1 : c is ' ' or '\t' or '\xA0' ? 0 : char.IsLetterOrDigit(c) || c == '_' ? 1 : 2;
}
